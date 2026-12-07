using System.Security.Cryptography;
using System.Text;

namespace SteamPrefill.Handlers
{
    public static class CachedChunkFilter
    {
        public const string CacheDirectoryVariable = "LANCACHE_CACHE_DIR";
        private const string SteamCacheIdentifier = "steam";
        private const long SliceSizeBytes = 1024 * 1024;
        private const int ParallelFileChecks = 32;

        public static string CacheDirectory
        {
            get
            {
                var directory = Environment.GetEnvironmentVariable(CacheDirectoryVariable);
                return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory) ? directory : null;
            }
        }

        public static List<QueuedRequest> RemoveCachedChunks(List<QueuedRequest> requests, string cacheDirectory)
        {
            var isCached = new bool[requests.Count];
            Parallel.For(0, requests.Count, new ParallelOptions { MaxDegreeOfParallelism = ParallelFileChecks },
                index => isCached[index] = IsChunkCached(requests[index], cacheDirectory));
            return requests.Where((_, index) => !isCached[index]).ToList();
        }

        public static bool IsChunkCached(QueuedRequest request, string cacheDirectory)
        {
            var uri = $"/depot/{request.DepotId}/chunk/{request.ChunkId}";
            var sliceCount = Math.Max(1, (request.CompressedLength + SliceSizeBytes - 1) / SliceSizeBytes);
            for (long slice = 0; slice < sliceCount; slice++)
            {
                var firstByte = slice * SliceSizeBytes;
                var lastByte = firstByte + SliceSizeBytes - 1;
                var cacheKey = $"{SteamCacheIdentifier}{uri}bytes={firstByte}-{lastByte}";
                if (!File.Exists(CacheFilePath(cacheDirectory, cacheKey)))
                {
                    return false;
                }
            }
            return true;
        }

        public static string CacheFilePath(string cacheDirectory, string cacheKey)
        {
#pragma warning disable CA5351
            string hash = HexMate.Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(cacheKey)), HexFormattingOptions.Lowercase);
#pragma warning restore CA5351
            return Path.Combine(cacheDirectory, hash[30..], hash[28..30], hash);
        }
    }
}
