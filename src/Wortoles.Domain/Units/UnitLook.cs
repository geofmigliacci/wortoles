namespace Wortoles.Domain.Units;

/// <summary>What can be chosen about how a unit looks: a person's <see cref="Look"/> or a <see cref="HorseLook"/>.</summary>
public abstract record UnitLook
{
    /// <summary>Whether the game has such a look.</summary>
    public abstract bool IsValid { get; }
}