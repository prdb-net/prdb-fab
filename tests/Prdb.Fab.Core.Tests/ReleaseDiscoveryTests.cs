using Prdb.Fab.Core.Catalogue;
using Prdb.Fab.Core.ReleaseDiscovery;

using Xunit;

namespace Prdb.Fab.Core.Tests;

public sealed class ReleaseDiscoveryTests
{
    [Fact]
    public void The_attribute_guid_wins_over_every_other_shape()
    {
        Assert.Equal("attribute-id", ReleaseIdentity.From(" attribute-id ", "https://indexer.invalid/details/uri-id"));
    }

    [Fact]
    public void A_uri_guid_uses_its_last_path_segment()
    {
        Assert.Equal("stable-id", ReleaseIdentity.From(null, "https://indexer.invalid/details/stable-id"));
    }

    [Fact]
    public void A_spotweb_message_id_is_already_an_identity()
    {
        Assert.Equal("<post.42@example.invalid>", ReleaseIdentity.From(null, "<post.42@example.invalid>"));
    }

    [Fact]
    public void A_title_has_one_punctuation_and_extension_independent_form()
    {
        Assert.Equal("a release title 2026", ComparisonForm.Of(" A.Release_Title-2026.mkv "));
    }

    [Fact]
    public void The_identification_state_set_is_closed_in_one_place()
    {
        Assert.Equal(
            ["Unexamined", "Unremarkable", "Awaiting", "Matched", "SiteOnly", "Ambiguous", "Unknown"],
            Enum.GetNames<IdentificationState>());
    }

    [Fact]
    public void Historical_work_preserves_measured_head_and_minimum_capacity()
    {
        var plan = IndexerQueryBudget.Plan(1000, 0, new(2026, 10, 22, 0, 0, 0, TimeSpan.Zero),
            measuredHeadPages: 1, minimumRemaining: 373, searchableWanted: 1, manualRemaining: 2);
        Assert.Equal(96, plan.HeadReserve);
        Assert.Equal(373, plan.MinimumReserve);
        Assert.Equal(98, plan.SearchReserve);
        Assert.Equal(433, plan.AvailableFor(IndexerQueryPurpose.OptionalHistory));
        Assert.Equal(531, plan.AvailableFor(IndexerQueryPurpose.ManualSearch));
        Assert.Equal(904, plan.AvailableFor(IndexerQueryPurpose.MinimumWindow));
    }

    [Fact]
    public void A_small_plan_reports_the_shortfall_and_still_allows_head_polling()
    {
        var plan = new IndexerBudgetPlan(10, 0, 96, 373, 0);
        Assert.Equal(459, plan.RequiredShortfall);
        Assert.Equal(0, plan.AvailableFor(IndexerQueryPurpose.OptionalHistory));
        Assert.Equal(0, plan.AvailableFor(IndexerQueryPurpose.ManualSearch));
        Assert.Equal(10, plan.AvailableFor(IndexerQueryPurpose.Walk));
    }

    [Theory]
    [InlineData("A Long Title", "Some Site", "A Long Title")]
    [InlineData("It's: a -- Title!", null, "It s a Title")]
    [InlineData("Scene 3", "SomeSite", "SomeSite Scene 3")]
    [InlineData("One", "Some.Site", "Some Site One")]
    [InlineData("Mommy's", "Some Site", "Some Site Mommy s")]
    [InlineData("Don\u2019t", "Some Site", "Some Site Don t")]
    [InlineData("Mommy's Girl", "Some Site", "Mommy s Girl")]
    public void A_search_adds_the_site_only_to_a_title_too_thin_to_stand_alone(
        string title,
        string? site,
        string query) =>
        Assert.Equal(query, WantedSearchTitle.QueryFor(title, site));

    [Theory]
    [InlineData("Scene 3", null)]
    [InlineData("One", "")]
    [InlineData("One", "123")]
    [InlineData("3", "Some Site")]
    [InlineData("...", "Some Site")]
    [InlineData("somesite 3", "SomeSite")]
    [InlineData("Site", "Some Site")]
    public void A_title_that_brings_nothing_beyond_its_site_is_not_searched_for(string title, string? site) =>
        Assert.Null(WantedSearchTitle.QueryFor(title, site));
}
