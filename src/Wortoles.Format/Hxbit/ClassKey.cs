namespace Wortoles.Format.Hxbit;

/// <summary>How an object written in full at some place names its class, after its uid.</summary>
public enum ClassKey
{
    /// <summary>Not at all: the field can hold only one class.</summary>
    None,

    /// <summary>By the hash of the class name.</summary>
    Hash,

    /// <summary>By the place of the class in the header.</summary>
    Index,
}