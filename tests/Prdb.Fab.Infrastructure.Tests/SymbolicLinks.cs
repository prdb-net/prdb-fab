using Xunit;

namespace Prdb.Fab.Infrastructure.Tests;

/// <summary>Directory links for the tests about never following one.</summary>
internal static class SymbolicLinks
{
    /// <summary>
    /// Links <paramref name="link"/> to <paramref name="target"/>, or skips the
    /// test on a Windows that does not let this user create one.
    /// </summary>
    /// <remarks>
    /// Windows wants developer mode or an administrator for it. Anywhere else
    /// the failure is the test's own and is thrown.
    /// </remarks>
    public static void ToDirectory(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception refused) when (OperatingSystem.IsWindows()
                                        && refused is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Windows does not let this user create a symbolic link. Turn on developer mode to run this test.");
        }
    }
}
