using Wortoles.Domain.Chests;

namespace Wortoles.Domain.Tests.Chests;

public class ChestLayoutTests
{
    [Fact]
    public void CanPlace_RespectsTallItemsAndWidth()
    {
        // 3 wide; a 1x2 item sits in cell 0, so cell 3 (below it) is blocked but cell 4 is free.
        int[] grid = [7, 0, 0, 0, 0, 0];
        static (int, int) Tall(int uid) => (1, 2);
        ChestLayout.CanPlace(grid, 3, 0, 1, 1, 1, Tall).Should().BeFalse();
        ChestLayout.CanPlace(grid, 3, 1, 1, 1, 1, Tall).Should().BeTrue();
        ChestLayout.CanPlace(grid, 3, 2, 0, 2, 1, Tall).Should().BeFalse(); // runs off the right edge
        ChestLayout.CanPlace(grid, 3, 0, 0, 1, 1, Tall).Should().BeFalse(); // occupied
    }
}