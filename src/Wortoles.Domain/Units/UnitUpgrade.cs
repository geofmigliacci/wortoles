
namespace Wortoles.Domain.Units;

/// <summary>An attribute bonus of a unit (<c>st.Unit.upgrades</c>): <c>Value</c> is added to the class's starting value.</summary>
public sealed record UnitUpgrade(string Attribute, bool Base, int Value);