namespace Wortoles.Format.HashLink;

/// <summary>The bytecode instructions the editor looks for, by their number in the file; HashLink has about a hundred.</summary>
public enum HashLinkOp : byte
{
    LoadInt = 1,
    Call2 = 26,
    GetGlobal = 36,
    Field = 38,
    SetField = 39,
    Ref = 87,
}