using Pennington.Highlighting;

namespace Pennington.Tests.Highlighting;

public class TextMateHighlighterTests
{
    private readonly TextMateHighlighter _highlighter;

    public TextMateHighlighterTests()
    {
        var registry = new TextMateLanguageRegistry();
        _highlighter = new TextMateHighlighter(registry);
    }

    [Fact]
    public void Highlight_UnknownLanguage_ReturnsHtmlEncodedFallback()
    {
        var code = "<div>hello</div>";

        var result = _highlighter.Highlight(code, "nonexistentlanguage12345");

        result.ShouldContain("&lt;div&gt;");
    }

    private const string TallyGrammar = """
        {
          // a tiny grammar: `total` is a keyword, numbers are numeric constants
          "scopeName": "source.tally",
          "patterns": [
            { "name": "comment.line.number-sign.tally", "match": "#.*$" },
            { "name": "keyword.control.tally", "match": "\\b(total|count)\\b" },
            { "name": "constant.numeric.tally", "match": "\\b\\d+\\b" }
          ]
        }
        """;

    [Fact]
    public void Highlight_CustomGrammar_EmitsHljsClasses()
    {
        var highlighter = new TextMateHighlighter(new TextMateLanguageRegistry().AddGrammar("tally", TallyGrammar));

        var result = highlighter.Highlight("total 42 # <done>", "tally");

        result.ShouldContain("<span class=\"hljs-keyword\">total</span>");
        result.ShouldContain("<span class=\"hljs-number\">42</span>");
        result.ShouldContain("<span class=\"hljs-comment\"># &lt;done&gt;</span>");
    }

    [Fact]
    public void Highlight_CustomGrammar_MatchesLanguageCaseInsensitively()
    {
        var highlighter = new TextMateHighlighter(new TextMateLanguageRegistry().AddGrammar("Tally", TallyGrammar));

        highlighter.Highlight("count 1", "TALLY").ShouldContain("<span class=\"hljs-keyword\">count</span>");
    }

    [Fact]
    public void Highlight_CustomGrammar_OverridesBuiltInLanguage()
    {
        var highlighter = new TextMateHighlighter(new TextMateLanguageRegistry().AddGrammar("json", TallyGrammar));

        highlighter.Highlight("total 42", "json").ShouldContain("<span class=\"hljs-keyword\">total</span>");
    }

    [Fact]
    public void Highlight_CustomGrammar_LeavesBuiltInLanguagesWorking()
    {
        var highlighter = new TextMateHighlighter(new TextMateLanguageRegistry().AddGrammar("tally", TallyGrammar));

        highlighter.Highlight("var x = \"hi\";", "csharp").ShouldContain("hljs-string");
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "patterns": [] }""")]
    [InlineData("""[]""")]
    public void AddGrammar_InvalidGrammar_Throws(string grammarJson)
    {
        Should.Throw<ArgumentException>(() => new TextMateLanguageRegistry().AddGrammar("tally", grammarJson));
    }
}
