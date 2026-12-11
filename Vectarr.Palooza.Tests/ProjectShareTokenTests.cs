using System.Text.RegularExpressions;
using Vectarr.Palooza.Classes.Projects;
using Xunit;

namespace Vectarr.Palooza.Tests
{
    public class ProjectShareTokenTests
    {
        [Fact]
        public void TokenIs32UrlSafeBytesAndOnlyItsHashWouldBeStored()
        {
            var token = ProjectShareTokens.Create();

            Assert.Matches(new Regex("^[A-Za-z0-9_-]{43}$"), token);
            Assert.DoesNotContain('+', token);
            Assert.DoesNotContain('/', token);
            Assert.DoesNotContain('=', token);

            var padded = token.Replace('-', '+').Replace('_', '/');
            padded += new string('=', (4 - padded.Length % 4) % 4);
            var bytes = Convert.FromBase64String(padded);
            Assert.Equal(ProjectShareTokens.TokenByteLength, bytes.Length);
            Assert.True(bytes.Length >= 32);

            var hash = ProjectShareTokens.HashHex(token);
            Assert.Equal(64, hash.Length);
            Assert.NotEqual(token, hash);
            Assert.DoesNotContain(token, hash, StringComparison.Ordinal);
        }

        [Fact]
        public void HashCompareIsExactAndRejectsADifferentToken()
        {
            var token = ProjectShareTokens.Create();
            var hash = ProjectShareTokens.HashHex(token);

            Assert.True(ProjectShareTokens.FixedEquals(hash, ProjectShareTokens.HashPresented(token)));
            Assert.False(ProjectShareTokens.FixedEquals(hash, ProjectShareTokens.HashPresented(ProjectShareTokens.Create())));
            Assert.False(ProjectShareTokens.FixedEquals(null, ProjectShareTokens.HashPresented(token)));
            Assert.False(ProjectShareTokens.FixedEquals(hash, ProjectShareTokens.HashPresented(new string('a', 300))));
        }

        [Fact]
        public void CustomerPathUsesTheProjectsRoute()
        {
            Assert.Equal("/projects/abc", ProjectShareTokens.CustomerPath("abc"));
        }
    }
}
