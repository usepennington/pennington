using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Pennington.Highlighting;
using Pennington.Infrastructure;

namespace Pennington.Tests.Highlighting;

public class HighlightingServiceTests
{
    [Fact]
    public void AddTextMateGrammar_RoutesFenceThroughBuiltInTextMateHighlighter()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPennington(penn =>
        {
            penn.SiteTitle = "Custom Grammar";
            penn.Highlighting.AddTextMateGrammar("tally", """
                {
                  "scopeName": "source.tally",
                  "patterns": [ { "name": "keyword.control.tally", "match": "\\btotal\\b" } ]
                }
                """);
        });
        using var provider = services.BuildServiceProvider();

        var result = provider.GetRequiredService<HighlightingService>().Highlight("total 42", "tally");

        result.ShouldContain("<span class=\"hljs-keyword\">total</span>");
    }

    [Fact]
    public void Highlight_NoRegisteredHighlighters_FallsBackToPlainText()
    {
        var service = new HighlightingService([]);

        var result = service.Highlight("var x = 1;", "csharp");

        result.ShouldBe("var x = 1;");
    }

    [Fact]
    public void Highlight_SingleHighlighterForLanguage_ReturnsThatHighlighterOutput()
    {
        var service = new HighlightingService([new CSharpHighlighter()]);

        var result = service.Highlight("var x = 1;", "csharp");

        result.ShouldBe("<span class=\"cs\">var x = 1;</span>");
    }

    [Fact]
    public void Highlight_MultipleHighlightersForSameLanguage_HighestPriorityWins()
    {
        var service = new HighlightingService([new CSharpHighlighter(), new PremiumCSharpHighlighter()]);

        var result = service.Highlight("var x = 1;", "csharp");

        result.ShouldBe("<span class=\"premium-cs\">var x = 1;</span>");
    }

    [Fact]
    public void Highlight_LanguageNotSupported_FallsBackToPlainText()
    {
        var service = new HighlightingService([new CSharpHighlighter()]);

        var result = service.Highlight("print('hello')", "python");

        result.ShouldBe("print(&#39;hello&#39;)");
    }

    [Fact]
    public void Highlight_WildcardHighlighterAtHigherPriority_BeatsPlainTextFallback()
    {
        var service = new HighlightingService([new HighPriorityWildcardHighlighter()]);

        var result = service.Highlight("anything", "rust");

        result.ShouldBe("<span class=\"wild\">anything</span>");
    }

    [Fact]
    public void Highlight_HtmlSpecialChars_AreEncodedByFallback()
    {
        var service = new HighlightingService([]);

        var result = service.Highlight("<div>", "html");

        result.ShouldBe("&lt;div&gt;");
    }

    [Fact]
    public void Highlight_UnknownLanguage_EmitsInfoDiagnosticOncePerLanguage()
    {
        var diagnostics = new DiagnosticContext();
        var service = new HighlightingService([new CSharpHighlighter()], CreateAccessor(diagnostics));

        service.Highlight("foo", "rust");
        service.Highlight("bar", "rust");
        service.Highlight("baz", "python");

        diagnostics.Diagnostics.Count.ShouldBe(2);
        diagnostics.Diagnostics[0].Severity.ShouldBe(DiagnosticSeverity.Info);
        diagnostics.Diagnostics[0].Message.ShouldContain("rust");
        diagnostics.Diagnostics[0].Source.ShouldBe(nameof(HighlightingService));
        diagnostics.Diagnostics[1].Severity.ShouldBe(DiagnosticSeverity.Info);
        diagnostics.Diagnostics[1].Message.ShouldContain("python");
    }

    [Fact]
    public void Highlight_UnknownLanguage_DedupsCaseInsensitively()
    {
        var diagnostics = new DiagnosticContext();
        var service = new HighlightingService([new CSharpHighlighter()], CreateAccessor(diagnostics));

        service.Highlight("foo", "Rust");
        service.Highlight("bar", "rust");
        service.Highlight("baz", "RUST");

        diagnostics.Diagnostics.Count.ShouldBe(1);
    }

    [Fact]
    public void Highlight_KnownLanguage_DoesNotEmitDiagnostic()
    {
        var diagnostics = new DiagnosticContext();
        var service = new HighlightingService([new CSharpHighlighter()], CreateAccessor(diagnostics));

        service.Highlight("var x = 1;", "csharp");

        diagnostics.HasAny.ShouldBeFalse();
    }

    [Fact]
    public void Highlight_EmptyLanguage_DoesNotEmitDiagnostic()
    {
        var diagnostics = new DiagnosticContext();
        var service = new HighlightingService([new CSharpHighlighter()], CreateAccessor(diagnostics));

        service.Highlight("plain", "");
        service.Highlight("plain", "   ");

        diagnostics.HasAny.ShouldBeFalse();
    }

    [Fact]
    public void Highlight_WildcardHighlighterClaimsLanguage_DoesNotEmitDiagnostic()
    {
        var diagnostics = new DiagnosticContext();
        var service = new HighlightingService(
            [new HighPriorityWildcardHighlighter()],
            CreateAccessor(diagnostics));

        service.Highlight("anything", "rust");

        diagnostics.HasAny.ShouldBeFalse();
    }

    [Fact]
    public void Highlight_NullHttpContextAccessor_DoesNotThrow()
    {
        var service = new HighlightingService([new CSharpHighlighter()]);

        Should.NotThrow(() => service.Highlight("foo", "rust"));
    }

    private static IHttpContextAccessor CreateAccessor(DiagnosticContext diagnostics)
    {
        var services = new ServiceCollection();
        services.AddSingleton(diagnostics);
        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        return new HttpContextAccessor { HttpContext = httpContext };
    }

    // -- Stub highlighters ------------------------------------------------

    private class CSharpHighlighter : ICodeHighlighter
    {
        public IReadOnlySet<string> SupportedLanguages { get; } = new HashSet<string> { "csharp", "cs" };
        public int Priority => 50;
        public string Highlight(string code, string language) => $"<span class=\"cs\">{code}</span>";
    }

    private class PremiumCSharpHighlighter : ICodeHighlighter
    {
        public IReadOnlySet<string> SupportedLanguages { get; } = new HashSet<string> { "csharp", "cs" };
        public int Priority => 100;
        public string Highlight(string code, string language) => $"<span class=\"premium-cs\">{code}</span>";
    }

    private class HighPriorityWildcardHighlighter : ICodeHighlighter
    {
        public IReadOnlySet<string> SupportedLanguages { get; } = new HashSet<string> { "*" };
        public int Priority => 10;
        public string Highlight(string code, string language) => $"<span class=\"wild\">{code}</span>";
    }
}