using System.Globalization;

using Wortoles.App.Converters;

namespace Wortoles.App.Tests.Converters;

public class FileSizeConverterTests
{
    [Fact]
    public void Convert_FormatsBytesLikeAFileManager_AndIgnoresWhatIsNotANumber()
    {
        FileSizeConverter converter = new();
        object? Size(object value) => converter.Convert(value, typeof(string), null, CultureInfo.InvariantCulture);

        Size(512L).Should().Be("512 B");
        Size(1536L).Should().Be("1.5 KB");
        Size(5497558138880L).Should().Be("5120 GB");
        Size("x").Should().BeNull();
    }
}