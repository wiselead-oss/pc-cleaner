namespace PcCleaner.Core.Models;

/// <summary>What a file is for, as far as its extension says. Used to answer "what is using my space?".</summary>
public enum FileCategory
{
    Videos,
    Pictures,
    Music,
    Documents,
    Archives,
    DiskImages,
    Apps,
    Code,
    Other,
}

public static class FileCategories
{
    private static readonly Dictionary<string, FileCategory> ByExtension = Build();

    public static IReadOnlyList<FileCategory> All { get; } = Enum.GetValues<FileCategory>();

    /// <summary>Sentence-case name for the UI.</summary>
    public static string Title(FileCategory category) => category switch
    {
        FileCategory.Videos => "Videos",
        FileCategory.Pictures => "Pictures",
        FileCategory.Music => "Music",
        FileCategory.Documents => "Documents",
        FileCategory.Archives => "Archives",
        FileCategory.DiskImages => "Disk images and VMs",
        FileCategory.Apps => "Apps and system",
        FileCategory.Code => "Code and data",
        _ => "Other",
    };

    /// <summary>A few words on what lands in the category, shown under its name.</summary>
    public static string Hint(FileCategory category) => category switch
    {
        FileCategory.Videos => "mp4, mkv, mov, avi",
        FileCategory.Pictures => "jpg, png, heic, raw, psd",
        FileCategory.Music => "mp3, flac, wav, m4a",
        FileCategory.Documents => "pdf, docx, xlsx, pptx, txt",
        FileCategory.Archives => "zip, 7z, rar, tar, installers",
        FileCategory.DiskImages => "iso, vhdx, vmdk, wim",
        FileCategory.Apps => "exe, dll, sys, msi",
        FileCategory.Code => "source, json, logs, databases",
        _ => "everything else",
    };

    /// <summary>Classifies an extension, with or without its leading dot, in any case.</summary>
    public static FileCategory Classify(string? extension)
    {
        if (string.IsNullOrEmpty(extension))
        {
            return FileCategory.Other;
        }

        string key = extension[0] == '.' ? extension[1..] : extension;
        return ByExtension.TryGetValue(key, out FileCategory category) ? category : FileCategory.Other;
    }

    private static Dictionary<string, FileCategory> Build()
    {
        var map = new Dictionary<string, FileCategory>(StringComparer.OrdinalIgnoreCase);

        void Add(FileCategory category, string extensions)
        {
            foreach (string ext in extensions.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                map[ext] = category;
            }
        }

        Add(FileCategory.Videos, "mp4 mkv mov avi wmv flv webm m4v mpg mpeg mts m2ts vob");
        Add(FileCategory.Pictures, "jpg jpeg png gif bmp tif tiff webp heic heif raw cr2 cr3 nef arw dng psd ai svg ico xcf");
        Add(FileCategory.Music, "mp3 flac wav aac m4a ogg opus wma aiff mid midi");
        Add(FileCategory.Documents, "pdf doc docx xls xlsx ppt pptx odt ods odp txt rtf md epub mobi csv pages numbers key one pst ost");
        Add(FileCategory.Archives, "zip 7z rar tar gz tgz bz2 xz zst cab msix appx apk jar nupkg whl");
        Add(FileCategory.DiskImages, "iso img vhd vhdx vmdk vdi qcow2 wim esd dmg ova ovf");
        Add(FileCategory.Apps, "exe dll sys msi msp drv ocx scr mui cat pak asar node so dylib");
        Add(FileCategory.Code, "cs csproj sln js jsx mjs ts tsx py pyc java class kt go rs c cpp h hpp swift rb php sh ps1 bat cmd "
            + "html htm css scss json xml yaml yml toml ini cfg config log db sqlite sqlite3 mdb ldf mdf bak map lock pdb obj o a lib");

        return map;
    }
}
