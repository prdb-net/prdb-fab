namespace Prdb.Fab.Core.Catalogue;

/// <summary>The yes-or-no answers owned by the connected prdb account.</summary>
public enum AccountPreferenceKind
{
    WantedVideo,
    FavouriteActor,
    FavouriteSite,

    /// <summary>
    /// ADR 0070. Unlike the other three, setting it takes something away that
    /// clearing it does not bring back: the Site's Favourite and its Wanted
    /// Videos.
    /// </summary>
    IgnoredSite,
}
