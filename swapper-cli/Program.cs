using System.Text.Json;
using System.Text.Json.Serialization;
using CUE4Parse.Compression;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.VirtualFileSystem;
using Newtonsoft.Json;
using STJ = System.Text.Json.JsonSerializer;

namespace SwapperCli;

public sealed class DynamicKeyInput
{
    [JsonPropertyName("pakFilename")]
    public string PakFilename { get; set; } = string.Empty;

    [JsonPropertyName("pakGuid")]
    public string PakGuid { get; set; } = string.Empty;

    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;
}

public sealed class ScanRequest
{
    [JsonPropertyName("paksDir")]
    public string PaksDir { get; set; } = string.Empty;

    [JsonPropertyName("mainKey")]
    public string MainKey { get; set; } = string.Empty;

    [JsonPropertyName("dynamicKeys")]
    public List<DynamicKeyInput> DynamicKeys { get; set; } = [];

    [JsonPropertyName("assetIds")]
    public List<string> AssetIds { get; set; } = [];

    [JsonPropertyName("mappingsPath")]
    public string? MappingsPath { get; set; }
}

public sealed class BlockDetail
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("ucasOffset")]
    public long UcasOffset { get; set; }

    [JsonPropertyName("compressedSize")]
    public uint CompressedSize { get; set; }

    [JsonPropertyName("uncompressedSize")]
    public uint UncompressedSize { get; set; }

    [JsonPropertyName("method")]
    public string Method { get; set; } = string.Empty;
}

public sealed class ContainerDetail
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("tocVersion")]
    public string TocVersion { get; set; } = string.Empty;

    [JsonPropertyName("flags")]
    public string Flags { get; set; } = string.Empty;

    [JsonPropertyName("blockSize")]
    public uint BlockSize { get; set; }

    [JsonPropertyName("methods")]
    public List<string> Methods { get; set; } = [];

    [JsonPropertyName("containerHeaderVersion")]
    public string? ContainerHeaderVersion { get; set; }
}

public sealed class AssetScanEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("found")]
    public bool Found { get; set; }

    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("vfs")]
    public string? Vfs { get; set; }

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("offset")]
    public long Offset { get; set; }

    [JsonPropertyName("compression")]
    public string? Compression { get; set; }

    [JsonPropertyName("encrypted")]
    public bool Encrypted { get; set; }

    [JsonPropertyName("chunkId")]
    public string? ChunkId { get; set; }

    [JsonPropertyName("blockCount")]
    public int BlockCount { get; set; }

    [JsonPropertyName("compressedBytes")]
    public long CompressedBytes { get; set; }

    [JsonPropertyName("blocks")]
    public List<BlockDetail> Blocks { get; set; } = [];

    [JsonPropertyName("exports")]
    public List<string> Exports { get; set; } = [];

    [JsonPropertyName("nameMap")]
    public List<string> NameMap { get; set; } = [];

    [JsonPropertyName("importCount")]
    public int ImportCount { get; set; }

    [JsonPropertyName("exportsJson")]
    public string? ExportsJson { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public sealed class ScanResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("cliVersion")]
    public int CliVersion { get; set; } = 3;

    [JsonPropertyName("game")]
    public string Game { get; set; } = "GAME_UE6_0";

    [JsonPropertyName("mountedVfsCount")]
    public int MountedVfsCount { get; set; }

    [JsonPropertyName("totalFiles")]
    public int TotalFiles { get; set; }

    [JsonPropertyName("oodleReady")]
    public bool OodleReady { get; set; }

    [JsonPropertyName("mappingsLoaded")]
    public bool MappingsLoaded { get; set; }

    [JsonPropertyName("mappingsFile")]
    public string? MappingsFile { get; set; }

    [JsonPropertyName("mappingsError")]
    public string? MappingsError { get; set; }

    [JsonPropertyName("containers")]
    public List<ContainerDetail> Containers { get; set; } = [];

    [JsonPropertyName("assets")]
    public List<AssetScanEntry> Assets { get; set; } = [];

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length < 2 || args[0] != "scan")
        {
            Console.Error.WriteLine("Usage: SwapperCli scan <request.json>");
            return 1;
        }

        var reqPath = Path.GetFullPath(args[1]);
        if (!File.Exists(reqPath))
        {
            Console.WriteLine(STJ.Serialize(new ScanResponse
            {
                Ok = false,
                Error = $"Request file not found: {reqPath}",
            }));
            return 1;
        }

        try
        {
            var rawJson = await File.ReadAllTextAsync(reqPath);
            var req = STJ.Deserialize<ScanRequest>(rawJson) ?? new ScanRequest();
            if (string.IsNullOrWhiteSpace(req.PaksDir) || !Directory.Exists(req.PaksDir))
            {
                Console.WriteLine(STJ.Serialize(new ScanResponse
                {
                    Ok = false,
                    Error = "Paks directory does not exist",
                }));
                return 1;
            }

            var baseDir = AppContext.BaseDirectory;
            var oodlePath = Path.Combine(baseDir, OodleHelper.OodleFileName);
            await OodleHelper.InitializeAsync(oodlePath);
            var zlibPath = Path.Combine(baseDir, ZlibHelper.DllName);
            await ZlibHelper.InitializeAsync(zlibPath);

            var version = new VersionContainer(EGame.GAME_UE6_0);
            using var provider = new DefaultFileProvider(
                req.PaksDir,
                SearchOption.TopDirectoryOnly,
                version,
                StringComparer.OrdinalIgnoreCase
            );

            provider.Initialize();

            bool mappingsLoaded = false;
            string? mappingsFile = null;
            string? mappingsError = null;
            if (!string.IsNullOrWhiteSpace(req.MappingsPath) && File.Exists(req.MappingsPath))
            {
                try
                {
                    provider.MappingsContainer = new FileUsmapTypeMappingsProvider(req.MappingsPath);
                    mappingsLoaded = true;
                    mappingsFile = Path.GetFileName(req.MappingsPath);
                }
                catch (Exception ex)
                {
                    mappingsError = ex.Message;
                }
            }

            var keys = new Dictionary<FGuid, FAesKey>();
            if (!string.IsNullOrWhiteSpace(req.MainKey))
            {
                keys[new FGuid()] = new FAesKey(req.MainKey.Trim());
            }
            foreach (var dk in req.DynamicKeys)
            {
                if (string.IsNullOrWhiteSpace(dk.PakGuid) || string.IsNullOrWhiteSpace(dk.Key))
                    continue;
                try
                {
                    keys[new FGuid(dk.PakGuid.Trim())] = new FAesKey(dk.Key.Trim());
                }
                catch
                {
                    // Skip malformed key entry
                }
            }

            if (keys.Count > 0)
            {
                await provider.SubmitKeysAsync(keys);
            }
            await provider.MountAsync();

            var filesList = provider.Files.Values.ToList();
            var containers = new Dictionary<string, ContainerDetail>(StringComparer.OrdinalIgnoreCase);
            var results = new List<AssetScanEntry>();

            foreach (var assetId in req.AssetIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var entry = new AssetScanEntry { Id = assetId };
                try
                {
                    var suffix = $"/{assetId}.uasset";
                    var match = filesList.FirstOrDefault(f =>
                        f.Path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ||
                        (f.NameWithoutExtension.Equals(assetId, StringComparison.OrdinalIgnoreCase) &&
                         f.Extension.Equals("uasset", StringComparison.OrdinalIgnoreCase)));

                    if (match is null)
                    {
                        entry.Found = false;
                        results.Add(entry);
                        continue;
                    }

                    entry.Found = true;
                    entry.Path = match.Path;
                    entry.Size = match.Size;

                    if (match is FIoStoreEntry ioEntry)
                    {
                        var reader = ioEntry.IoStoreReader;
                        entry.Vfs = reader.Name;
                        entry.Offset = ioEntry.Offset;
                        entry.Compression = ioEntry.CompressionMethod.ToString();
                        entry.Encrypted = ioEntry.IsEncrypted;
                        entry.ChunkId = ioEntry.ChunkId.ToString();

                        var toc = reader.TocResource;
                        string? containerHeaderVersion = null;
                        string? containerHeaderError = null;
                        try
                        {
                            containerHeaderVersion = reader.ContainerHeader?.Version.ToString();
                        }
                        catch (Exception chEx)
                        {
                            containerHeaderError = chEx.Message;
                        }

                        if (!containers.ContainsKey(reader.Name))
                        {
                            containers[reader.Name] = new ContainerDetail
                            {
                                Name = reader.Name,
                                TocVersion = toc.Header.Version.ToString(),
                                Flags = toc.Header.ContainerFlags.ToString(),
                                BlockSize = toc.Header.CompressionBlockSize,
                                Methods = toc.CompressionMethods.Select(m => m.ToString()).ToList(),
                                ContainerHeaderVersion = containerHeaderVersion ?? containerHeaderError,
                            };
                        }

                        var blockSize = toc.Header.CompressionBlockSize;
                        if (blockSize > 0)
                        {
                            var firstBlock = (int)(ioEntry.Offset / blockSize);
                            var lastBlock = (int)(((ioEntry.Offset + ioEntry.Size + blockSize - 1) / blockSize) - 1);
                            if (firstBlock >= 0 && lastBlock >= firstBlock && lastBlock < toc.CompressionBlocks.Length)
                            {
                                entry.BlockCount = lastBlock - firstBlock + 1;
                                long totalCompressed = 0;
                                for (int b = firstBlock; b <= lastBlock; b++)
                                {
                                    var blk = toc.CompressionBlocks[b];
                                    totalCompressed += blk.CompressedSize;
                                    entry.Blocks.Add(new BlockDetail
                                    {
                                        Index = b,
                                        UcasOffset = blk.Offset,
                                        CompressedSize = blk.CompressedSize,
                                        UncompressedSize = blk.UncompressedSize,
                                        Method = toc.CompressionMethods[blk.CompressionMethodIndex].ToString(),
                                    });
                                }
                                entry.CompressedBytes = totalCompressed;
                            }
                        }
                    }
                    else if (match is VfsEntry vfsEntry)
                    {
                        entry.Vfs = vfsEntry.Vfs.Name;
                    }

                    try
                    {
                        var pkg = provider.LoadPackage(match);
                        entry.Exports = pkg.GetExports()
                            .Select(exp => $"{exp.ExportType}:{exp.Name}")
                            .Take(8)
                            .ToList();

                        if (pkg is IoPackage ioPkg)
                        {
                            entry.ImportCount = ioPkg.ImportMapLength;
                            entry.NameMap = ioPkg.NameMap
                                .Select(n => n.Name ?? string.Empty)
                                .Where(s => !string.IsNullOrEmpty(s))
                                .Take(40)
                                .ToList();
                        }

                        try
                        {
                            var jsonText = JsonConvert.SerializeObject(pkg.GetExports(), Formatting.None);
                            entry.ExportsJson = jsonText.Length > 2400 ? jsonText[..2400] : jsonText;
                        }
                        catch (Exception serEx)
                        {
                            entry.Error = $"Export JSON: {serEx.Message}";
                        }
                    }
                    catch (Exception loadEx)
                    {
                        entry.Error = $"LoadPackage: {loadEx.Message}";
                    }
                }
                catch (Exception ex)
                {
                    entry.Error = ex.Message;
                }

                results.Add(entry);
            }

            Console.WriteLine(STJ.Serialize(new ScanResponse
            {
                Ok = true,
                CliVersion = 3,
                Game = EGame.GAME_UE6_0.ToString(),
                MountedVfsCount = provider.MountedVfs.Count,
                TotalFiles = provider.Files.Count,
                OodleReady = OodleHelper.Instance is not null,
                MappingsLoaded = mappingsLoaded,
                MappingsFile = mappingsFile,
                MappingsError = mappingsError,
                Containers = containers.Values.ToList(),
                Assets = results,
            }));
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(STJ.Serialize(new ScanResponse
            {
                Ok = false,
                Error = ex.ToString(),
            }));
            return 1;
        }
    }
}
