using Microsoft.Extensions.Caching.Memory;

namespace Blinds;

/// <summary>Short-lived development PDFs. A private size limit avoids evicting other MVC caches.</summary>
public sealed class PreviewDocuments : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 32 * 1024 * 1024 });

    public void Store(Guid id, string owner, byte[] pdf) => cache.Set((id, owner), pdf, new MemoryCacheEntryOptions
    {
        Size = pdf.Length,
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15)
    });

    public byte[]? Find(Guid id, string owner) => cache.Get<byte[]>((id, owner));
    public void Dispose() => cache.Dispose();
}
