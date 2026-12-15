using Wortoles.Format.Haxe;

namespace Wortoles.Format.Tests.Haxe;

public class HaxeSerializerTests
{
    private readonly HaxeSerializer haxe = new();

    [Fact]
    public void Writes_like_Haxe_and_caches_repeated_strings()
    {
        haxe.Serialize(new Dictionary<string, object?> { ["foo"] = 12 }).Should().Be("oy3:fooi12g");
        haxe.Serialize(new List<object?> { "ab", "ab", "cd" }).Should().Be("ay2:abR0y2:cdh");
    }

    [Fact]
    public void Dynamic_tree_round_trips()
    {
        Dictionary<string, object?> tree = new()
        {
            ["name"] = "a b é",
            ["n"] = 0,
            ["i"] = -5,
            ["d"] = 1.25,
            ["nan"] = double.NaN,
            ["inf"] = double.NegativeInfinity,
            ["t"] = true,
            ["none"] = null,
            ["list"] = new List<object?> { 1, null, null, "x", new Dictionary<string, object?> { ["k"] = "x" } },
            ["date"] = new DateTime(2020, 3, 4, 5, 6, 7),
        };
        haxe.Deserialize(haxe.Serialize(tree)).Should().BeEquivalentTo(tree, o => o.WithStrictOrdering());
    }

    [Fact]
    public void Reads_what_the_game_writes_and_this_writer_does_not()
    {
        haxe.Deserialize("p").Should().Be(double.PositiveInfinity);
        haxe.Deserialize("li1i2h").Should().BeEquivalentTo(new object?[] { 1, 2 }, o => o.WithStrictOrdering());
        haxe.Deserialize("by1:ai1h").Should().BeEquivalentTo(new Dictionary<string, object?> { ["a"] = 1 });
        haxe.Deserialize("q:1i10:2i20h").Should().BeEquivalentTo(new Dictionary<int, object?> { [1] = 10, [2] = 20 });
        haxe.Deserialize("Mi1y1:ah").Should().BeEquivalentTo(new Dictionary<object, object?> { [1] = "a" });
        List<object?> list = (List<object?>)haxe.Deserialize("aoy1:xi1gr1h")!;
        list[1].Should().BeSameAs(list[0], "an object reference is the same instance");
    }

    [Fact]
    public void Unsupported_or_broken_data_throws_InvalidDataException()
    {
        // A class instance, a truncated string and object, a missing number, references to nothing, and no data.
        foreach (string text in new[] { "cy3:Foo", "y10:abc", "oy1:a", "i", "R5", "r0", "" })
        {
            haxe.Invoking(h => h.Deserialize(text)).Should().Throw<InvalidDataException>(text);
        }
    }

    [Fact]
    public void Typed_round_trip_with_names_defaults_and_nesting()
    {
        Sample s = new("Bob", 2, null, [new Inner(1), new Inner(2)], new Dictionary<string, int> { ["a"] = 3 }, new DateTime(2021, 1, 2, 3, 4, 5), Flag: false);
        Dictionary<string, object?> tree = new()
        {
            ["name"] = "Bob",
            ["score"] = 2,
            ["optional"] = null,
            ["items"] = new List<object?> { new Dictionary<string, object?> { ["id"] = 1 }, new Dictionary<string, object?> { ["id"] = 2 } },
            ["counts"] = new Dictionary<string, object?> { ["a"] = 3 },
            ["when"] = new DateTime(2021, 1, 2, 3, 4, 5),
            ["flag"] = false,
        };
        haxe.Deserialize<Sample>(haxe.Serialize(tree)).Should().BeEquivalentTo(s);
    }

    [Fact]
    public void Typed_reading_takes_defaults_widens_ints_and_names_the_path_of_a_mismatch()
    {
        Sample s = haxe.Deserialize<Sample>("oy4:namey1:Xy5:otheri1y5:scorei3g")!;
        (s.Name, s.Score, s.Flag).Should().Be(("X", 3.0, true)); // the int is widened, the flag keeps its constructor default
        s.Items.Should().BeNull();

        haxe.Invoking(h => h.Deserialize<Sample>("oy4:namei5g")).Should().Throw<InvalidDataException>().WithMessage("*$.name*Int32*String*");
    }

    private sealed record Inner(int Id);

    private sealed record Sample(
        string Name,
        double Score,
        int? Optional,
        List<Inner> Items,
        Dictionary<string, int> Counts,
        [property: HaxeName("when")] DateTime Date,
        object? Extra = null,
        bool Flag = true);
}