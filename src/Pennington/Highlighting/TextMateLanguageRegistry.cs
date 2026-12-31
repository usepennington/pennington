namespace Pennington.Highlighting;

using System.Text;
using System.Text.Json;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars.Reader;
using TextMateSharp.Internal.Types;
using TextMateSharp.Registry;
using TextMateSharp.Themes;

/// <summary>
/// Registry over the built-in TextMate grammar set plus any custom grammars added with
/// <see cref="AddGrammar"/>. Exposes the underlying <see cref="Registry"/> and resolves a
/// language identifier to its TextMate scope.
/// </summary>
public sealed class TextMateLanguageRegistry
{
    private readonly Registry _registry;
    private readonly CustomGrammarRegistryOptions _registryOptions;
    private readonly Dictionary<string, string> _customScopes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes the registry over the built-in grammar set.</summary>
    public TextMateLanguageRegistry()
    {
        _registryOptions = new CustomGrammarRegistryOptions(new RegistryOptions(ThemeName.DarkPlus));
        _registry = new Registry(_registryOptions);
    }

    /// <summary>Gets the internal TextMate registry instance.</summary>
    internal Registry Registry => _registry;

    /// <summary>
    /// Adds a custom TextMate grammar and routes <paramref name="languageId"/> fences to it.
    /// A custom grammar wins over a built-in one registered under the same language identifier.
    /// </summary>
    /// <param name="languageId">The fence language identifier (e.g. <c>mylang</c>), matched case-insensitively.</param>
    /// <param name="grammarJson">The TextMate grammar as JSON (<c>.tmLanguage.json</c>); it must declare a <c>scopeName</c>.</param>
    /// <returns>This instance, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="grammarJson"/> is not valid JSON or has no <c>scopeName</c>.</exception>
    public TextMateLanguageRegistry AddGrammar(string languageId, string grammarJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(languageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(grammarJson);

        var scopeName = ReadScopeName(grammarJson);
        _registryOptions.Add(scopeName, grammarJson);
        _customScopes[languageId] = scopeName;
        return this;
    }

    /// <summary>
    /// Resolves the TextMate scope name for a language identifier — custom grammars first,
    /// then the built-in set — or <see langword="null"/> when unknown.
    /// </summary>
    internal string? GetScopeNameForLanguage(string languageId) =>
        _customScopes.TryGetValue(languageId, out var scopeName)
            ? scopeName
            : _registryOptions.BuiltIn.GetScopeByLanguageId(languageId.ToLowerInvariant());

    private static string ReadScopeName(string grammarJson)
    {
        try
        {
            using var document = JsonDocument.Parse(grammarJson, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });

            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("scopeName", out var element)
                && element.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(element.GetString()))
            {
                return element.GetString()!;
            }
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("The TextMate grammar is not valid JSON.", nameof(grammarJson), ex);
        }

        throw new ArgumentException("The TextMate grammar must declare a \"scopeName\".", nameof(grammarJson));
    }

    /// <summary>Serves custom grammars by scope name; everything else falls through to the built-in set.</summary>
    private sealed class CustomGrammarRegistryOptions(RegistryOptions builtIn) : IRegistryOptions
    {
        private readonly Dictionary<string, string> _grammars = new(StringComparer.Ordinal);

        public RegistryOptions BuiltIn => builtIn;

        public void Add(string scopeName, string grammarJson) => _grammars[scopeName] = grammarJson;

        public IRawGrammar GetGrammar(string scopeName)
        {
            if (!_grammars.TryGetValue(scopeName, out var grammarJson))
            {
                return builtIn.GetGrammar(scopeName);
            }

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(grammarJson));
            using var reader = new StreamReader(stream);
            return GrammarReader.ReadGrammarSync(reader);
        }

        public IRawTheme GetTheme(string scopeName) => builtIn.GetTheme(scopeName);

        public ICollection<string> GetInjections(string scopeName) => builtIn.GetInjections(scopeName);

        public IRawTheme GetDefaultTheme() => builtIn.GetDefaultTheme();
    }
}
