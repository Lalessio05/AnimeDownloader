using AngleSharp.Dom;

namespace CrawlAnime;
public class Program
{
     static async Task Main(string[] args)
    {
        string mainUrl = @"https://www.animeworld.ac/play/boku-no-hero-academia-4-ita.mUFTm/lGYU0L";
        string downloadFolder = @"E:\Media\Anime\My Hero Academia\S4";
        Crawler crawler = new (mainUrl,downloadFolder);
        await crawler.Start();
    }
}