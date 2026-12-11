using Microsoft.Extensions.Configuration;
using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed record StoredBidLotFile(string StoredFileName, long ByteSize, string ContentType);

    public interface IBidLotFileStore
    {
        Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken);
        Stream OpenRead(string storedFileName);
    }

    public sealed class LocalBidLotFileStore : IBidLotFileStore
    {
        private readonly string _directory;

        public LocalBidLotFileStore(IConfiguration configuration)
        {
            var root = configuration["FileStorage:BasePath"];
            if (string.IsNullOrWhiteSpace(root))
            {
                root = Path.Combine(Path.GetTempPath(), "vectarr-bid-lots");
            }

            _directory = Path.Combine(root, "bid-lots");
            Directory.CreateDirectory(_directory);
        }

        public async Task<StoredBidLotFile> SaveAsync(string originalFileName, Stream content, CancellationToken cancellationToken)
        {
            var extension = Path.GetExtension(originalFileName);
            if (!BidLotFileTypes.IsAllowed(originalFileName))
            {
                extension = "";
            }

            var stored = Guid.NewGuid().ToString("N") + extension.ToLowerInvariant();
            var path = Path.Combine(_directory, stored);
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await content.CopyToAsync(output, cancellationToken);
            return new StoredBidLotFile(stored, output.Length, BidLotFileTypes.ContentType(originalFileName));
        }

        public Stream OpenRead(string storedFileName)
        {
            var safe = Path.GetFileName(storedFileName);
            var path = Path.Combine(_directory, safe);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Bid lot file was not found.", safe);
            }

            return File.OpenRead(path);
        }
    }
}
