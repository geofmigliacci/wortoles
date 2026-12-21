using Wortoles.App.Pages.Inventory;
using Wortoles.App.Services;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Tests.Pages.Inventory;

public class AddItemViewModelTests
{
    private static readonly Item Falcon = Entry("LayerFalcon", "Falcon Layer", "ArmorLayer");
    private static readonly Item Bait = Entry("RatBait", "Rat Bait", "Oil");
    private readonly IItemEffectText effects = Substitute.For<IItemEffectText>();

    public AddItemViewModelTests()
    {
        effects.Describe(Falcon).Returns("Critical Hit +6%");
        effects.Describe(Bait).Returns((string?)null);
    }

    [Fact]
    public void Attachments_SayWhatTheyDo_AndHaveNoFieldsNorId()
    {
        AddItemViewModel dialog = new([Falcon, Bait], Substitute.For<IItemIconProvider>(), effects);

        dialog.IsAttachment.Should().BeTrue();
        dialog.Results.Select(c => (c.Name, c.Line, c.Tip)).Should().Equal(("Falcon Layer", "Critical Hit +6%", null), ("Rat Bait", null, null));
    }

    [Theory]
    [InlineData("critical", "Falcon Layer")] // what it does
    [InlineData("BAIT", "Rat Bait")]
    [InlineData("RatBait", null)] // the id is not shown, so it is not searched
    public void Attachments_AreFoundByNameAndEffect(string search, string? expected)
    {
        AddItemViewModel dialog = new([Falcon, Bait], Substitute.For<IItemIconProvider>(), effects) { Search = search };

        dialog.Results.Select(c => c.Name).Should().Equal(expected is null ? [] : [expected]);
    }

    [Fact]
    public void Items_KeepTheirTypeAndFields_AndAreFoundByNameAndId()
    {
        AddItemViewModel dialog = new([Falcon, Bait], Substitute.For<IItemIconProvider>()) { Search = "ratbait" };

        dialog.IsAttachment.Should().BeFalse();
        dialog.Results.Should().ContainSingle().Which.Should().Match<AddCandidate>(c => c.Name == "Rat Bait" && c.Line == "Type of RatBait" && c.Tip == "RatBait");
    }

    [Fact]
    public void NoResult_SuggestsAnEffect_OnlyWhereEffectsAreSearched()
    {
        AddItemViewModel items = new([Falcon, Bait], Substitute.For<IItemIconProvider>()) { Search = "zzz" };
        AddItemViewModel attachments = new([Falcon, Bait], Substitute.For<IItemIconProvider>(), effects) { Search = "zzz" };

        items.Notice!.Message.Should().Be("Try another name.");
        attachments.Notice!.Message.Should().Be("Try another name, or an effect like \"dexterity\".");
    }

    private static Item Entry(string kind, string name, string type) => new(kind, name, type, new IconRef("icons.png", 0, 0, 32, 32), 1, 1) { TypeName = $"Type of {kind}" };
}