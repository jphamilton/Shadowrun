using System.Reflection;
using System.Runtime.CompilerServices;

namespace Shadowrun.Playthrough;

/// <summary>
/// Writes a whole object graph to bytes and reads it back, private fields included, so a running room can be restored
/// in the middle. Objects that belong to the shared game data are written as a number instead.
/// </summary>
internal sealed class ObjectSnapshot
{
    private enum Tag : byte
    {
        Null,
        Shared,
        Seen,
        New,
        Boxed
    }

    private readonly Dictionary<object, int> _sharedIds = new(ReferenceEqualityComparer.Instance);
    private readonly List<object> _shared = [];
    private readonly Dictionary<Type, FieldInfo[]> _fields = [];
    private BinaryWriter _writer = new(Stream.Null);
    private BinaryReader _reader = new(Stream.Null);
    private Dictionary<object, int> _writtenIds = [];
    private Dictionary<Type, int> _writtenTypes = [];
    private List<object?> _read = [];
    private List<Type> _readTypes = [];

    /// <summary>Marks everything reachable from <paramref name="root"/> as game data that never changes.</summary>
    public void Share(object root)
    {
        var todo = new Stack<object>();
        todo.Push(root);
        while (todo.TryPop(out object? item))
        {
            Type type = item.GetType();
            if (type.IsPrimitive || type.IsEnum || item is Type or Pointer)
            {
                continue;
            }

            if (!type.IsValueType)
            {
                if (!_sharedIds.TryAdd(item, _shared.Count))
                {
                    continue;
                }

                _shared.Add(item);
            }

            if (item is string or Delegate)
            {
                continue;
            }

            if (item is Array array)
            {
                Type element = ElementOf(type);
                if (!element.IsPrimitive && !element.IsEnum)
                {
                    foreach (object? value in array)
                    {
                        if (value is not null)
                        {
                            todo.Push(value);
                        }
                    }
                }

                continue;
            }

            foreach (FieldInfo field in FieldsOf(type))
            {
                if (!field.FieldType.IsPrimitive && !field.FieldType.IsEnum && field.GetValue(item) is { } value)
                {
                    todo.Push(value);
                }
            }
        }
    }

    public byte[] Save(object root)
    {
        using var stream = new MemoryStream();
        _writer = new BinaryWriter(stream);
        _writtenIds = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        _writtenTypes = [];
        Write(root, typeof(object));
        _writer.Flush();
        return stream.ToArray();
    }

    public object Load(byte[] bytes)
    {
        _reader = new BinaryReader(new MemoryStream(bytes));
        _read = [];
        _readTypes = [];
        return Read(typeof(object)) ?? throw new InvalidDataException("The snapshot is empty.");
    }

    private static Type ElementOf(Type array) =>
        array.GetElementType() ?? throw new NotSupportedException($"{array} has no element type.");

    private static bool IsPlainStruct(Type type) => type.IsValueType && Nullable.GetUnderlyingType(type) is null;

    private FieldInfo[] FieldsOf(Type type)
    {
        if (_fields.TryGetValue(type, out FieldInfo[]? known))
        {
            return known;
        }

        var fields = new List<FieldInfo>();
        for (Type? level = type; level is not null && level != typeof(object); level = level.BaseType)
        {
            fields.AddRange(level.GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        }

        return _fields[type] = [.. fields];
    }

    private void Write(object? item, Type slot)
    {
        if (slot.IsPrimitive || slot.IsEnum)
        {
            WriteNumber(item ?? throw new InvalidDataException($"A {slot} is missing."));
            return;
        }

        if (IsPlainStruct(slot))
        {
            WriteFields(item, slot);
            return;
        }

        if (item is null)
        {
            _writer.Write((byte)Tag.Null);
            return;
        }

        Type type = item.GetType();
        if (type.IsValueType)
        {
            _writer.Write((byte)Tag.Boxed);
            WriteType(type);
            Write(item, type);
        }
        else if (_sharedIds.TryGetValue(item, out int shared))
        {
            _writer.Write((byte)Tag.Shared);
            _writer.Write(shared);
        }
        else if (_writtenIds.TryGetValue(item, out int seen))
        {
            _writer.Write((byte)Tag.Seen);
            _writer.Write(seen);
        }
        else
        {
            _writtenIds[item] = _writtenIds.Count;
            _writer.Write((byte)Tag.New);
            WriteType(type);
            WriteContent(item, type);
        }
    }

    private void WriteContent(object item, Type type)
    {
        switch (item)
        {
            case string text:
                _writer.Write(text);
                break;
            case Delegate or Type:
                throw new NotSupportedException($"A snapshot cannot hold {type}.");
            case Array array:
                WriteArray(array, ElementOf(type));
                break;
            default:
                WriteFields(item, type);
                break;
        }
    }

    private void WriteArray(Array array, Type element)
    {
        if (array.Rank != 1)
        {
            throw new NotSupportedException("A snapshot holds arrays of one dimension only.");
        }

        _writer.Write(array.Length);
        if (element.IsPrimitive)
        {
            var bytes = new byte[Buffer.ByteLength(array)];
            Buffer.BlockCopy(array, 0, bytes, 0, bytes.Length);
            _writer.Write(bytes);
            return;
        }

        foreach (object? value in array)
        {
            Write(value, element);
        }
    }

    private void WriteFields(object? item, Type type)
    {
        foreach (FieldInfo field in FieldsOf(type))
        {
            Write(field.GetValue(item), field.FieldType);
        }
    }

    private void WriteType(Type type)
    {
        if (_writtenTypes.TryGetValue(type, out int id))
        {
            _writer.Write(id);
            return;
        }

        _writer.Write(_writtenTypes.Count);
        _writtenTypes[type] = _writtenTypes.Count;
        _writer.Write(type.AssemblyQualifiedName ?? throw new NotSupportedException($"{type} has no full name."));
    }

    private object? Read(Type slot)
    {
        if (slot.IsPrimitive)
        {
            return ReadNumber(slot);
        }

        if (slot.IsEnum)
        {
            return Enum.ToObject(slot, ReadNumber(Enum.GetUnderlyingType(slot)));
        }

        if (IsPlainStruct(slot))
        {
            object value = RuntimeHelpers.GetUninitializedObject(slot);
            ReadFields(value, slot);
            return value;
        }

        return (Tag)_reader.ReadByte() switch
        {
            Tag.Null => null,
            Tag.Shared => _shared[_reader.ReadInt32()],
            Tag.Seen => _read[_reader.ReadInt32()],
            Tag.Boxed => Read(ReadType()),
            Tag.New => ReadContent(ReadType()),
            _ => throw new InvalidDataException("The snapshot is damaged.")
        };
    }

    private object ReadContent(Type type)
    {
        int id = _read.Count;
        _read.Add(null);
        if (type == typeof(string))
        {
            string text = _reader.ReadString();
            _read[id] = text;
            return text;
        }

        if (type.IsArray)
        {
            return ReadArray(id, ElementOf(type));
        }

        object item = RuntimeHelpers.GetUninitializedObject(type);
        _read[id] = item;
        ReadFields(item, type);
        return item;
    }

    private Array ReadArray(int id, Type element)
    {
        var array = Array.CreateInstance(element, _reader.ReadInt32());
        _read[id] = array;
        if (element.IsPrimitive)
        {
            byte[] bytes = _reader.ReadBytes(Buffer.ByteLength(array));
            Buffer.BlockCopy(bytes, 0, array, 0, bytes.Length);
            return array;
        }

        for (int i = 0; i < array.Length; i++)
        {
            array.SetValue(Read(element), i);
        }

        return array;
    }

    private void ReadFields(object item, Type type)
    {
        foreach (FieldInfo field in FieldsOf(type))
        {
            field.SetValue(item, Read(field.FieldType));
        }
    }

    private Type ReadType()
    {
        int id = _reader.ReadInt32();
        if (id == _readTypes.Count)
        {
            string name = _reader.ReadString();
            _readTypes.Add(Type.GetType(name) ?? throw new InvalidDataException($"The type {name} is unknown."));
        }

        return _readTypes[id];
    }

    private void WriteNumber(object value)
    {
        object number = value is Enum ? Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType())) : value;
        switch (number)
        {
            case bool v: _writer.Write(v); break;
            case byte v: _writer.Write(v); break;
            case sbyte v: _writer.Write(v); break;
            case short v: _writer.Write(v); break;
            case ushort v: _writer.Write(v); break;
            case int v: _writer.Write(v); break;
            case uint v: _writer.Write(v); break;
            case long v: _writer.Write(v); break;
            case ulong v: _writer.Write(v); break;
            case char v: _writer.Write((ushort)v); break;
            case float v: _writer.Write(v); break;
            case double v: _writer.Write(v); break;
            default: throw new NotSupportedException($"A snapshot cannot hold {number.GetType()}.");
        }
    }

    private object ReadNumber(Type type) => Type.GetTypeCode(type) switch
    {
        TypeCode.Boolean => _reader.ReadBoolean(),
        TypeCode.Byte => _reader.ReadByte(),
        TypeCode.SByte => _reader.ReadSByte(),
        TypeCode.Int16 => _reader.ReadInt16(),
        TypeCode.UInt16 => _reader.ReadUInt16(),
        TypeCode.Int32 => _reader.ReadInt32(),
        TypeCode.UInt32 => _reader.ReadUInt32(),
        TypeCode.Int64 => _reader.ReadInt64(),
        TypeCode.UInt64 => _reader.ReadUInt64(),
        TypeCode.Char => (char)_reader.ReadUInt16(),
        TypeCode.Single => _reader.ReadSingle(),
        TypeCode.Double => _reader.ReadDouble(),
        _ => throw new NotSupportedException($"A snapshot cannot hold {type}.")
    };
}
