using InsightHub.Application.ViewModels;
using InsightHub.Domain.Entities;

namespace InsightHub.Infrastructure.Services;

public static class NewsMapper
{
    public static NewsArticle ToDomain(NewsResponseVM dto, string track)
    {
        return new NewsArticle
        {
            Title = dto.Title,
            Url = dto.Url,
            ImageUrl = dto.UrlToImage,
            SourceName = dto.Source?.Name ?? string.Empty,
            PublishedAt = dto.PublishedAt,
            Track = track,
            Tags = ExtractTags(dto.Title + " " + dto.Description)
        };
    }

    private static List<string> ExtractTags(string text)
    {
        bool Has(string keyword) => TextMatch.ContainsWord(text, keyword);

        var tags = new List<string>();
        if (Has("api") || Has("backend") || Has("server") ||
            Has("rest") || Has("graphql") || Has("microservice") ||
            Has("node.js") || Has("django") ||
            Has("asp.net") || Has("fastapi") || Has("laravel"))
            tags.Add("Back-End");

        if (Has("spring boot") || Has("react") || Has("frontend") || Has("css") ||
            Has("html") || Has("vue") || Has("angular") ||
            Has("tailwind") || Has("webpack") || Has("vite") ||
            Has("svelte") || Has("typescript frontend"))
            tags.Add("Front-End");

        if (Has("full stack") || Has("fullstack") || Has("next.js") ||
            Has("mern stack") || Has("mean stack") ||
            Has("web development") || Has("web app"))
            tags.Add("Full Stack");

        if (Has("embedded") || Has("iot") || Has("microcontroller") ||
            Has("raspberry pi") || Has("arduino") || Has("firmware") ||
            Has("rtos") || Has("stm32") || Has("esp32") ||
            Has("fpga") || Has("embedded linux"))
            tags.Add("Embedded");

        if (Has("machine learning") || Has("deep learning") || Has("neural network") ||
            Has("llm") || Has("generative ai") || Has("nlp") ||
            Has("gpt") || Has("transformer") || Has("fine-tuning") ||
            Has("artificial intelligence") || Has("chatgpt"))
            tags.Add("AI");

        if (Has("analytics") || Has("dataset") ||
            Has("visualization") || Has("pandas framework") || Has("statistics") ||
            Has("analysis") || Has("business intelligence") || Has("sql") ||
            Has("data science") || Has("power bi") || Has("tableau") ||
            Has("jupyter") || Has("big data"))
            tags.Add("Data/Analysis");

        if (Has("testing") || Has("qa") || Has("quality") ||
            Has("selenium") || Has("jest") || Has("bug") ||
            Has("debugging") || Has("test") || Has("tester") || Has("tested") || Has("automated") ||
            Has("cypress") || Has("playwright") || Has("tdd"))
            tags.Add("QA/Testing");

        if (Has("mobile") || Has("android") || Has("ios") ||
            Has("flutter") || Has("swift") || Has("kotlin") ||
            Has("react native") || Has("smartphone") || Has("app store") ||
            Has("jetpack compose"))
            tags.Add("Mobile");

        if (Has("game development") || Has("game developer") ||
            Has("unity engine") || Has("unreal engine") ||
            Has("godot") || Has("gamedev") ||
            Has("game engine") || Has("indie game") ||
            Has("game programming") || Has("shader") ||
            Has("pixel art") || Has("multiplayer game") ||
            Has("video game development") || Has("game studio"))
            tags.Add("Game");

        if (Has("cybersecurity") || Has("vulnerability") || Has("vulnerabilities") || Has("exploit") ||
            Has("ransomware") || Has("data breach") || Has("malware") ||
            Has("penetration testing") || Has("zero-day") || Has("phishing") ||
            Has("ethical hacking") || Has("cve") || Has("hack") || Has("hacker") || Has("hacked") || Has("hacking") ||
            Has("security"))
            tags.Add("Cybersecurity");

        return tags;
    }
}
