using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.XPath;
using Spectre.Console;

namespace CrawlAnime;

internal class Crawler(string mainUrl, string downloadFolder)
{
    private readonly HttpClient _httpClient = new();

    private async Task<string> GetPageHtml(string url) =>
        await _httpClient.GetStringAsync(url);

    private static string GetUrl(IDocument document, string xPath)
    {
        var element = document.Body.SelectSingleNode(xPath) as IElement;
        return element?.GetAttribute("href") ?? throw new Exception($"URL non trovato: {xPath}");
    }

    private static int GetCountEpisodi(IDocument document)
    {
        var nodes = document.Body.SelectNodes(".//li[@class='episode']");
        return nodes?.Count ?? throw new Exception("Impossibile contare gli episodi");
    }

    public async Task Start()
    {
        var context = BrowsingContext.New(Configuration.Default);

        var mainHtml = await GetPageHtml(mainUrl);
        using var mainDoc = await context.OpenAsync(req => req.Content(mainHtml));

        int count = GetCountEpisodi(mainDoc);
        string firstLink = GetUrl(mainDoc, ".//a[@id='downloadLink']");

        await AnsiConsole.Progress()
            .Columns([
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new PercentageColumn(),
                new SpinnerColumn()
            ])
            .StartAsync(async ctx =>
            {
                var tasks = new List<Task>();
                var semaphore = new SemaphoreSlim(10);

                for (int i = 1; i <= count; i++)
                {
                    int epNum = i;
                    var task = ctx.AddTask($"Episodio {epNum:00}");

                    tasks.Add(Task.Run(async () =>
                    {
                        await semaphore.WaitAsync();
                        try
                        {
                            string epUrl = firstLink.Replace("Ep_01", $"Ep_{epNum:00}");
                            var epHtml = await GetPageHtml(epUrl);
                            using var epDoc = await context.OpenAsync(req => req.Content(epHtml));

                            string partialUrl = GetUrl(epDoc, ".//a").Replace("..", "");
                            var host = new Uri(epUrl).Host;
                            string fileUrl = $"https://{host}{partialUrl}";

                            await DownloadFile(fileUrl, task);
                        }
                        catch (Exception ex)
                        {
                            task.Description = $"[red]Err Ep {epNum:00}[/]: {ex.Message}";
                            task.StopTask();
                        }
                        finally
                        {
                            semaphore.Release();
                        }
                    }));
                }
                await Task.WhenAll(tasks);
            });
    }

    private async Task DownloadFile(string fileUrl, ProgressTask progress)
    {
        using var response = await _httpClient.GetAsync(fileUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? -1L;
        if (totalBytes != -1) progress.MaxValue = totalBytes;

        var fileName = Path.GetFileName(new Uri(fileUrl).LocalPath);
        var path = Path.Combine(downloadFolder, fileName);

        Directory.CreateDirectory(downloadFolder);

        await using var contentStream = await response.Content.ReadAsStreamAsync();
        await using var fileStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var buffer = new byte[8192];
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
            progress.Increment(bytesRead);
        }
    }
}