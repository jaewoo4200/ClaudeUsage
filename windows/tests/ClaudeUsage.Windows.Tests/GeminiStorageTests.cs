using System.IO;
using System.Security.Cryptography;
using System.Text;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Both files in a temporary folder, with real Windows encryption and invented values.</summary>
public sealed class GeminiStorageTests : IDisposable
{
    private static readonly GeminiWebSession Session = new("SID=secret-value", 2, Guid.NewGuid(), "scope");

    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "ClaudeUsage.Tests",
        Guid.NewGuid().ToString("N"));

    private string SessionPath => Path.Combine(_folder, "gemini-session.dat");

    private string RecordsPath => Path.Combine(_folder, "gemini-connection.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void ASessionIsEncryptedOnDiskAndReadBackUnchanged()
    {
        var store = new GeminiSessionStore(SessionPath);
        Assert.Null(store.Load());

        Assert.True(store.Save(Session, allowInteraction: false));

        Assert.Equal(Session, new GeminiSessionStore(SessionPath).Load());
        var bytes = File.ReadAllBytes(SessionPath);
        Assert.DoesNotContain("secret-value", Encoding.UTF8.GetString(bytes));
        var plaintext = ProtectedData.Unprotect(
            bytes,
            "ClaudeUsage.Windows/gemini.web-session/v1"u8.ToArray(),
            DataProtectionScope.CurrentUser);
        Assert.Equal(Session.ToJson(), Encoding.UTF8.GetString(plaintext));
    }

    [Fact]
    public void ClearingSucceedsWithAndWithoutASession()
    {
        var store = new GeminiSessionStore(SessionPath);
        Assert.True(store.Clear());
        store.Save(Session, allowInteraction: true);

        Assert.True(store.Clear());

        Assert.False(File.Exists(SessionPath));
        Assert.Null(store.Load());
    }

    [Fact]
    public async Task ADamagedSessionIsAReadFailureAndIsKept()
    {
        var store = new GeminiSessionStore(SessionPath);
        Directory.CreateDirectory(_folder);
        await File.WriteAllBytesAsync(SessionPath, [1, 2, 3, 4]);
        AssertReadFails(store);
        Assert.Equal([1, 2, 3, 4], await File.ReadAllBytesAsync(SessionPath));

        foreach (var content in new[] { "not json", "{}", """{"cookie":"analytics=1","accountIndex":0}""" })
        {
            await new DpapiSecretStore(SessionPath, "ClaudeUsage.Windows/gemini.web-session/v1").SaveAsync(content);
            AssertReadFails(store);
            Assert.True(File.Exists(SessionPath));
        }
    }

    [Fact]
    public async Task AnotherSecretsFileIsNotAcceptedAsAGeminiSession()
    {
        await new DpapiClaudeCookieStore(SessionPath).SaveAsync("sessionKey=fixture");

        AssertReadFails(new GeminiSessionStore(SessionPath));
    }

    [Fact]
    public void ALockedSessionFileCannotBeReplacedReadOrDeleted()
    {
        var store = new GeminiSessionStore(SessionPath);
        store.Save(Session, allowInteraction: true);
        using (new FileStream(SessionPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            AssertReadFails(store);
            Assert.False(store.Save(new GeminiWebSession("SID=new", 0), allowInteraction: false));
            Assert.False(store.Clear());
        }

        Assert.Equal(Session, store.Load());
    }

    [Fact]
    public void TheStoreCanBeUsedOnTheUiThread() => GeminiUiThread.Run(() =>
    {
        var store = new GeminiSessionStore(SessionPath);

        Assert.True(store.Save(Session, allowInteraction: true));
        Assert.Equal(Session, store.Load());
        Assert.True(store.Clear());
        return Task.CompletedTask;
    });

    [Fact]
    public void RecordsSurviveARestart()
    {
        var records = Records();

        Assert.True(new GeminiConnectionRecordStore(RecordsPath).Save(records));

        Assert.Equal(records, new GeminiConnectionRecordStore(RecordsPath).Current);
        Assert.Equal([RecordsPath], Directory.GetFiles(_folder));
    }

    [Fact]
    public void EmptyRecordsLeaveNoFile()
    {
        var store = new GeminiConnectionRecordStore(RecordsPath);
        Assert.True(store.Current.IsEmpty);
        Assert.True(store.Save(GeminiConnectionRecords.Empty));
        store.Save(Records());

        Assert.True(store.Save(GeminiConnectionRecords.Empty));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void TheCopyInMemoryCountsWhenTheDiskRefuses()
    {
        var store = new GeminiConnectionRecordStore(RecordsPath);
        store.Save(Records());
        var changed = Records() with
        {
            Source = Records().Source! with { LastAttemptAt = GeminiFixture.Start },
        };
        using (new FileStream(RecordsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(store.Save(changed));
            Assert.Equal(changed, store.Current);
        }

        Assert.Null(new GeminiConnectionRecordStore(RecordsPath).Current.Source?.LastAttemptAt);
        Assert.Equal([RecordsPath], Directory.GetFiles(_folder));
    }

    [Fact]
    public void AnApprovalIsDeletedWhenTheFileCannotBeRewritten()
    {
        var store = new GeminiConnectionRecordStore(RecordsPath);
        store.Save(Records());
        Directory.CreateDirectory(RecordsPath + ".tmp");

        Assert.False(store.Save(Records()));
        Assert.True(store.Save(Records() with { Source = null }));

        Assert.False(File.Exists(RecordsPath));
        Assert.Null(store.Current.Source);
        Assert.NotNull(store.Current.Failure);
    }

    [Fact]
    public void AFileThatIsLockedAtFirstIsReadLater()
    {
        new GeminiConnectionRecordStore(RecordsPath).Save(Records());
        var store = new GeminiConnectionRecordStore(RecordsPath);
        using (new FileStream(RecordsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.True(store.Current.IsEmpty);
        }

        Assert.Equal(Records(), store.Current);
    }

    [Fact]
    public void BothFilesLieInTheFolderOfTheApp()
    {
        Assert.EndsWith(@"\ClaudeUsage\gemini-session.dat", DpapiSecretStore.DefaultPath(GeminiSessionStore.FileName));
        Assert.EndsWith(
            @"\ClaudeUsage\gemini-connection.json",
            DpapiSecretStore.DefaultPath(GeminiConnectionRecordStore.FileName));
    }

    private static readonly GeminiRecoverySource Source = GeminiRecoverySource.Create(
        GeminiFixture.Store, 2, hasConsent: true, GeminiFixture.Start);

    private static GeminiConnectionRecords Records() => new(
        Source,
        new GeminiRecoveryAttempt(GeminiFixture.Start, GeminiRecoveryOutcome.TimedOut),
        new GeminiRefreshFailure(GeminiFixture.Start, GeminiUsageError.NoLimits, true, true));

    private static void AssertReadFails(GeminiSessionStore store)
    {
        var exception = Assert.Throws<GeminiUsageException>(store.Load);
        Assert.Equal(GeminiUsageError.KeychainRead, exception.Error);
        Assert.DoesNotContain("secret-value", exception.ToString());
    }
}
