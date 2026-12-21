using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Previews;

/// <summary>2026-12-20-7534j: a ticket branch preview's key is a DNS label of its project and ticket, cut with a hash so
/// its namespace poc-&lt;key&gt;-preview fits Kubernetes' 63.</summary>
public sealed class PreviewPlaceTests
{
    [Fact]
    public void LongKey_NamespaceFits63()
    {
        var project = new string('p', 40);

        var first = PreviewBranchKeys.For(project, "TICKET-" + new string('1', 40));
        var second = PreviewBranchKeys.For(project, "TICKET-" + new string('1', 39) + "2");

        PocPreviewNames.Namespace(first).Length.Should().BeLessThanOrEqualTo(63);
        first.Length.Should().BeLessThanOrEqualTo(PreviewBranchKeys.MaxChars);
        first.Should().NotBe(second, "two long tickets with one head keep apart by their hash");
    }

    [Fact]
    public void For_AShortKey_IsTheLowerCaseSlug()
    {
        PreviewBranchKeys.For("Web", "GH#42").Should().Be("web-gh-42");
        PreviewBranchKeys.For("--", "__").Should().Be("preview");
    }
}
