using Wortoles.Format.Edits;

namespace Wortoles.Format.Tests.Edits;

public class EditPlanTests
{
    private static readonly byte[] Body = [0, 1, 2, 3, 4, 5];

    [Fact]
    public void Apply_WritesEveryEdit_AndShiftFollowsTheBytesAfterThem()
    {
        EditPlan plan = new();
        plan.Add(new Splice(4, 1, [40]));
        plan.Add(new Splice(1, 2, [10, 11, 12]));

        plan.Apply(Body).Should().Equal(0, 10, 11, 12, 3, 40, 5);
        plan.Shift(5).Should().Be(6);
    }

    [Fact]
    public void Replace_DropsTheSmallerEditsInside()
    {
        EditPlan plan = new();
        plan.Add(new Splice(2, 1, [20]));
        plan.Replace(1, 3, [9]);

        plan.Apply(Body).Should().Equal(0, 9, 4, 5);
    }

    [Fact]
    public void Apply_RefusesEditsThatOverlap_OrLeaveTheBody()
    {
        EditPlan overlapping = new();
        overlapping.Add(new Splice(1, 3, [9]));
        overlapping.Add(new Splice(2, 3, [9]));
        EditPlan beyond = new();
        beyond.Add(new Splice(5, 2, [9]));

        overlapping.Invoking(p => p.Apply(Body)).Should().Throw<InvalidOperationException>().WithMessage("Overlapping*");
        beyond.Invoking(p => p.Apply(Body)).Should().Throw<InvalidOperationException>().WithMessage("*beyond end*");
    }
}