using System.Diagnostics.CodeAnalysis;

namespace Wortoles.Format.Hxbit;

[SuppressMessage("Naming", "CA1720", Justification = "Names mirror hxbit's PropTypeDesc constructors.")]
public enum TypeKind
{
    Int = 1, Float, Bool, String, Bytes, Ser, Enum, Map, Array, Obj, Alias, Vector, Null,
    Unknown, Dynamic, Int64, Flags, Custom, SerInterface, OldStruct, AliasCDB, NoSave, Struct,
}