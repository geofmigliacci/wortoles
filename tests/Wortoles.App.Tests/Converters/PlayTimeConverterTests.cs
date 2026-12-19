using System.Globalization;

using Wortoles.App.Converters;

namespace Wortoles.App.Tests.Converters;

public class PlayTimeConverterTests
{
    [Fact]
    public void Convert_CountsDaysAsHours_AndIgnoresWhatIsNotATime()
    {
        PlayTimeConverter converter = new();
        object? Text(object value) => converter.Convert(value, typeof(string), null, CultureInfo.InvariantCulture);

        Text(new TimeSpan(30, 5, 0)).Should().Be("Play time: 30h05");
        Text("x").Should().BeNull();
    }
}