using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Mappers;

namespace Wortoles.Infrastructure.Tests.Persistence;

/// <summary>The last check before a save is written. Each test hands it one thing that no edit asked for.</summary>
public class ObjectCheckTests
{
    private static readonly ObjectRecord Unit = At(1, "st.Unit", 0);
    private static readonly ObjectRecord Trait = At(2, "st.Trait", 10);
    private static readonly WalkResult Before = Save(Unit, Trait);

    [Fact]
    public void Verify_AcceptsASaveThatDidNotChange()
    {
        Verify(Save(Unit, Trait)).Should().NotThrow();
        VerifyCut(Save(Unit, Trait)).Should().NotThrow();
    }

    [Fact]
    public void Verify_RefusesAMissingObject()
    {
        Verify(Save(Unit)).Should().Throw<InvalidDataException>().WithMessage("*object count*");
    }

    [Fact]
    public void Verify_RefusesAnAddedObjectOfAnotherClass()
    {
        ObjectDelta added = new([], [(3, "st.Trait")]);

        Verify(Save(Unit, Trait, At(3, "st.Item", 20)), added).Should().Throw<InvalidDataException>().WithMessage("*added object 3*");
    }

    [Fact]
    public void Verify_RefusesAnObjectThatChangedClass()
    {
        Verify(Save(Unit, At(2, "st.Item", 10))).Should().Throw<InvalidDataException>().WithMessage("*object 2 changed class*");
    }

    [Fact]
    public void Verify_RefusesAnObjectThatMoved()
    {
        Verify(Save(Unit, At(2, "st.Trait", 11))).Should().Throw<InvalidDataException>().WithMessage("*object 2 moved*");
    }

    [Fact]
    public void VerifyCut_RefusesAMissingObject_ThatNoCutHeld()
    {
        VerifyCut(Save(Unit)).Should().Throw<InvalidDataException>().WithMessage("*object 2 was lost*");
    }

    [Fact]
    public void VerifyCut_RefusesANewObject()
    {
        VerifyCut(Save(Unit, Trait, At(3, "st.Item", 20))).Should().Throw<InvalidDataException>().WithMessage("*did not add*");
    }

    private static Action Verify(WalkResult after, params ObjectDelta[] deltas) => () => ObjectCheck.Verify(Before, after, new EditPlan(), deltas);

    private static Action VerifyCut(WalkResult after) => () => ObjectCheck.VerifyCut(Before, after, new EditPlan());

    private static ObjectRecord At(int uid, string cls, int begin) => new(uid, cls, begin, begin, begin + 10, null);

    private static WalkResult Save(params ObjectRecord[] objects) =>
        new() { Header = null!, Objects = [.. objects], End = 0, Stacks = [], Anon = [], BackRefs = [] }; // the check only looks at the objects
}