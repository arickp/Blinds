using Blinds.Controllers;

namespace Blinds.Tests;

public class SpecialistLabelTests
{
    [Theory]
    [InlineData("John Smith", "John S.")]
    [InlineData("  Ana   Maria  López  ", "Ana L.")]
    [InlineData("Alex", "Alex")]
    [InlineData("Jean-Luc o'Neil", "Jean-Luc O.")]
    [InlineData("Taylor J.", "Taylor J.")]
    public void ShowsFirstNameAndLastInitial(string name, string expected) =>
        Assert.Equal(expected, QuotesController.PreferredSpecialistLabel(name));
}
