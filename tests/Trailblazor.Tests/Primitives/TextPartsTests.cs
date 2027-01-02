using Trailblazor.Primitives;

namespace Trailblazor.Tests.Primitives;

public class TextPartsTests
{
    private readonly TextParts _parts = new();

    [Fact]
    public void Add_ShouldGiveTheWholeText_WhenItsLastPartIsIn()
    {
        Assert.Null(_parts.Add("Pine ", starts: true, continues: true));
        Assert.Null(_parts.Add("Hollow ", starts: false, continues: true));
        Assert.Equal("Pine Hollow loop", _parts.Add("loop", starts: false, continues: false));
        Assert.Equal("", _parts.Add(null, starts: false, continues: false));
    }

    // A connection lost partway through a text loses its last parts.
    [Fact]
    public void Add_ShouldStartAfresh_WhenAFirstPartFollowsAnUnfinishedText()
    {
        _parts.Add("Pine ", starts: true, continues: true);

        Assert.Equal("Eagle", _parts.Add("Eagle", starts: true, continues: false));
    }
}
