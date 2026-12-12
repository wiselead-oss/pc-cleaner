using PcCleaner.Core.Models;
using PcCleaner.Core.Scanning;

namespace PcCleaner.Core.Tests;

public sealed class StorageAnalyzerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pcc-storage-" + Guid.NewGuid().ToString("N"));

    public StorageAnalyzerTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string relative, int bytes, DateTime? lastWriteUtc = null)
    {
        string path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
        if (lastWriteUtc is { } when)
        {
            File.SetLastWriteTimeUtc(path, when);
        }
    }

    [Theory]
    [InlineData(".MP4", FileCategory.Videos)]
    [InlineData("jpg", FileCategory.Pictures)]
    [InlineData(".flac", FileCategory.Music)]
    [InlineData(".docx", FileCategory.Documents)]
    [InlineData(".7z", FileCategory.Archives)]
    [InlineData(".vhdx", FileCategory.DiskImages)]
    [InlineData(".dll", FileCategory.Apps)]
    [InlineData(".cs", FileCategory.Code)]
    [InlineData(".zzz", FileCategory.Other)]
    [InlineData("", FileCategory.Other)]
    [InlineData(null, FileCategory.Other)]
    public void Classify_PutsExtensionsInTheRightCategory(string? extension, FileCategory expected) =>
        Assert.Equal(expected, FileCategories.Classify(extension));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(29, 0)]
    [InlineData(100, 1)]
    [InlineData(200, 2)]
    [InlineData(500, 3)]
    [InlineData(2000, 4)]
    public void AgeBucket_GroupsByAge(int days, int expected) =>
        Assert.Equal(expected, CategoryStats.AgeBucket(TimeSpan.FromDays(days)));

    [Theory]
    [InlineData(10L, 0)]
    [InlineData(5L << 20, 1)]
    [InlineData(50L << 20, 2)]
    [InlineData(500L << 20, 3)]
    [InlineData(3L << 30, 4)]
    public void SizeBucket_GroupsBySize(long bytes, int expected) =>
        Assert.Equal(expected, CategoryStats.SizeBucket(bytes));

    [Fact]
    public async Task Analyze_TotalsEachFileUnderItsCategory()
    {
        Write("clips/a.mp4", 1000);
        Write("clips/b.mkv", 500);
        Write("docs/c.pdf", 200);
        Write("docs/d.unknown", 50);

        StorageReport report = await new StorageAnalyzer().AnalyzeAsync([_root]);

        Assert.Equal(1500, report.ByCategory[FileCategory.Videos].Bytes);
        Assert.Equal(2, report.ByCategory[FileCategory.Videos].Files);
        Assert.Equal(200, report.ByCategory[FileCategory.Documents].Bytes);
        Assert.Equal(50, report.ByCategory[FileCategory.Other].Bytes);
        Assert.Equal(1750, report.TotalBytes);
        Assert.Equal(4, report.TotalFiles);
    }

    [Fact]
    public async Task Analyze_RanksFoldersBySize_ByFirstFolderUnderTheRoot()
    {
        Write("big/deep/er/a.bin", 900);
        Write("big/b.bin", 100);
        Write("small/c.bin", 10);

        StorageView view = (await new StorageAnalyzer().AnalyzeAsync([_root])).View(null);

        Assert.Equal(2, view.Folders.Count);
        Assert.EndsWith("big", view.Folders[0].Label);
        Assert.Equal(1000, view.Folders[0].Bytes);
        Assert.Equal(2, view.Folders[0].Files);
    }

    [Fact]
    public async Task Analyze_FolderLabels_HaveNoDoubledSeparator_EvenWhenTheRootEndsWithOne()
    {
        Write("data/a.bin", 10);

        StorageView view = (await new StorageAnalyzer().AnalyzeAsync([_root + Path.DirectorySeparatorChar])).View(null);

        Assert.Equal(Path.Combine(_root, "data"), view.Folders[0].Label);
    }

    [Fact]
    public async Task Analyze_SplitsUsersOneLevelDeeper()
    {
        Write("Users/ana/a.txt", 100);
        Write("Users/ben/b.txt", 300);

        StorageView view = (await new StorageAnalyzer().AnalyzeAsync([_root])).View(null);

        Assert.Equal(2, view.Folders.Count);
        Assert.EndsWith("ben", view.Folders[0].Label);
        Assert.EndsWith("ana", view.Folders[1].Label);
    }

    [Fact]
    public async Task Analyze_BucketsByAge()
    {
        Write("new.txt", 10, DateTime.UtcNow);
        Write("old.txt", 20, DateTime.UtcNow.AddYears(-5));

        StorageView view = (await new StorageAnalyzer().AnalyzeAsync([_root])).View(null);

        Assert.Equal(10, view.Ages[0].Bytes);
        Assert.Equal(20, view.Ages[4].Bytes);
    }

    [Fact]
    public async Task View_FilteredToACategory_OnlyCountsThatCategory()
    {
        Write("v/a.mp4", 1000, DateTime.UtcNow.AddYears(-4));
        Write("p/b.png", 300, DateTime.UtcNow);

        StorageReport report = await new StorageAnalyzer().AnalyzeAsync([_root]);
        StorageView videos = report.View(new HashSet<FileCategory> { FileCategory.Videos });

        Assert.Equal(1000, videos.Bytes);
        Assert.Single(videos.Folders);
        Assert.Equal(".mp4", videos.Extensions[0].Label);
        Assert.Equal(1000, videos.Ages[4].Bytes);
        Assert.Equal(0, videos.Ages[0].Bytes);
    }

    [Fact]
    public async Task View_WithAnEmptyFilter_MeansEverything()
    {
        Write("a.mp4", 100);
        Write("b.png", 50);

        StorageReport report = await new StorageAnalyzer().AnalyzeAsync([_root]);

        Assert.Equal(150, report.View(new HashSet<FileCategory>()).Bytes);
        Assert.Equal(150, report.View(null).Bytes);
    }

    [Fact]
    public async Task Analyze_Cancelled_Throws()
    {
        Write("a.txt", 1);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new StorageAnalyzer().AnalyzeAsync([_root], cts.Token));
    }

    [Fact]
    public async Task Analyze_AMissingRoot_IsSkipped()
    {
        StorageReport report = await new StorageAnalyzer().AnalyzeAsync([Path.Combine(_root, "nope")]);

        Assert.Equal(0, report.TotalBytes);
    }
}

public sealed class StorageActionsTests
{
    [Theory]
    [InlineData(@"D:\wsl\Ubuntu\ext4.vhdx", StorageAdvice.VirtualDisk)]
    [InlineData(@"C:\Users\a\AppData\Local\Docker\wsl\data\ext4.vhdx", StorageAdvice.VirtualDisk)]
    [InlineData(@"C:\$Windows.~WS\Sources\install.esd", StorageAdvice.WindowsUpdate)]
    [InlineData(@"C:\$WinREAgent\Backup\winre.wim", StorageAdvice.WindowsUpdate)]
    [InlineData(@"C:\Program Files\WSL\system.vhd", StorageAdvice.SystemManaged)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Containers\x\sandbox.vhdx", StorageAdvice.SystemManaged)]
    [InlineData(@"C:\Windows\System32\big.dll", StorageAdvice.SystemManaged)]
    [InlineData(@"C:\pagefile.sys", StorageAdvice.SystemManaged)]
    [InlineData(@"D:\synology\resources\windows.iso", StorageAdvice.CanTrash)]
    [InlineData(@"D:\render-staging\a.mov", StorageAdvice.CanTrash)]
    [InlineData(@"C:\Users\a\Videos\movie.mp4", StorageAdvice.CanTrash)]
    public void Advise_DecidesWhatMayBeDoneWithAFile(string path, StorageAdvice expected) =>
        Assert.Equal(expected, StorageFileAdvisor.Advise(path));

    [Fact]
    public void Advise_AVhdxOutsideAnyKnownVmFolder_IsAnOrdinaryFile() =>
        Assert.Equal(StorageAdvice.CanTrash, StorageFileAdvisor.Advise(@"D:\vms\old-test.vhdx"));

    [Theory]
    [InlineData(@"D:\wsl\Ubuntu\ext4.vhdx", true)]
    [InlineData(@"D:\x\disk.VHD", true)]
    [InlineData(@"D:\x\movie.mp4", false)]
    [InlineData(@"D:\x\disk.iso", false)]
    public void OnlyVirtualDiskFilesAreEverPassedToDiskpart(string path, bool expected) =>
        Assert.Equal(expected, VirtualDiskShrinker.IsVirtualDiskPath(path));

    [Fact]
    public void DiskpartScript_AttachesReadOnlyThenCompactsAndDetaches()
    {
        string script = VirtualDiskShrinker.DiskpartScript(@"D:\wsl\Ubuntu\ext4.vhdx");

        Assert.Equal(
            [@"select vdisk file=""D:\wsl\Ubuntu\ext4.vhdx""", "attach vdisk readonly", "compact vdisk", "detach vdisk", "exit"],
            script.Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void DiskpartScript_RefusesAPathThatCouldInjectCommands()
    {
        Assert.Throws<ArgumentException>(() => VirtualDiskShrinker.DiskpartScript("D:\\a\r\ndetach vdisk.vhdx"));
        Assert.Throws<ArgumentException>(() => VirtualDiskShrinker.DiskpartScript("D:\\a\"b.vhdx"));
    }

    [Fact]
    public void TopFiles_KeepOnlyTheBiggestAndOrderThem()
    {
        var stats = new CategoryStats();
        for (int i = 1; i <= CategoryStats.TopFileCount + 5; i++)
        {
            stats.Add(".mov", "f", i * 1000L, DateTime.UtcNow, DateTime.UtcNow, $@"c:\{i}.mov");
        }

        Assert.Equal(CategoryStats.TopFileCount, stats.Top.Count);
        Assert.Equal((CategoryStats.TopFileCount + 5) * 1000L, stats.Top[0].SizeBytes);
        Assert.Equal(6000L, stats.Top[^1].SizeBytes);
    }

    [Fact]
    public void View_MergesTopFilesFromTheChosenCategories()
    {
        var report = new StorageReport();
        report.For(FileCategory.Videos).Add(".mov", "f", 900, DateTime.UtcNow, DateTime.UtcNow, "v.mov");
        report.For(FileCategory.Pictures).Add(".png", "f", 100, DateTime.UtcNow, DateTime.UtcNow, "p.png");

        Assert.Equal(["v.mov", "p.png"], report.View(null).TopFiles.Select(f => f.Path));
        Assert.Equal(["p.png"], report.View(new HashSet<FileCategory> { FileCategory.Pictures }).TopFiles.Select(f => f.Path));
    }
}

public sealed class FilePurgerTests : IDisposable
{
    // Every path in these tests is a temp file made here, or a path that does not exist. Nothing real is ever named.
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pcc-purge-" + Guid.NewGuid().ToString("N"));

    public FilePurgerTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public async Task Delete_RemovesAnOrdinaryFileAndCountsItsSize()
    {
        string file = Path.Combine(_dir, "a.mov");
        File.WriteAllBytes(file, new byte[1234]);

        var result = await new PcCleaner.Core.Trash.FilePurger().DeleteAsync([file]);

        Assert.False(File.Exists(file));
        Assert.Equal(1234, result.BytesFreed);
        Assert.Equal([file], result.SucceededPaths);
    }

    [Fact]
    public async Task Delete_LeavesAFolderAlone()
    {
        string sub = Path.Combine(_dir, "keep");
        Directory.CreateDirectory(sub);

        var result = await new PcCleaner.Core.Trash.FilePurger().DeleteAsync([sub]);

        Assert.True(Directory.Exists(sub));
        Assert.Empty(result.SucceededPaths);
        Assert.Single(result.FailedPaths);
    }

    [Fact]
    public async Task Delete_RefusesWindowsAndVirtualDiskPaths_BeforeLookingAtTheDisk()
    {
        // Invented names: they match the rules but do not exist, so the test can never touch a real file.
        var result = await new PcCleaner.Core.Trash.FilePurger().DeleteAsync(
            [@"C:\Windows\pcc-test-nonexistent.dll", @"Z:\wsl\pcc-test-nonexistent\ext4.vhdx"]);

        Assert.Empty(result.SucceededPaths);
        Assert.Equal(2, result.FailedPaths.Count);
        Assert.All(result.FailedPaths, f => Assert.Contains("left alone", f.Error));
    }

    [Fact]
    public async Task Delete_AMissingFile_IsReportedNotThrown()
    {
        var result = await new PcCleaner.Core.Trash.FilePurger().DeleteAsync([Path.Combine(_dir, "gone.mov")]);

        Assert.Single(result.FailedPaths);
    }
}
