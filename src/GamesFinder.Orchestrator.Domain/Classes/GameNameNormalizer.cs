using System.Text;

namespace GamesFinder.Orchestrator.Domain.Classes;

// Reduces a game name to lowercase words separated by single spaces, so names from different stores
// can be compared word by word: "Tom Clancy's Rainbow Six® Siege" -> "tom clancys rainbow six siege".
public static class GameNameNormalizer
{
  // Caps the number of candidates built from a single name: n words give n * (n + 1) / 2 sequences.
  private const int MaxWordsInLookupName = 32;

  public static string Normalize(string? name) => string.Join(' ', SplitIntoWords(name));

  // All contiguous word sequences of the name, normalized. A stored game matches a vendor title
  // when its normalized name equals one of them, so matches always cover whole words only.
  public static List<string> GetWordSequences(string? name)
  {
    var words = SplitIntoWords(name).Take(MaxWordsInLookupName).ToArray();
    var sequences = new List<string>();

    for (var start = 0; start < words.Length; start++)
      for (var length = 1; start + length <= words.Length; length++)
        sequences.Add(string.Join(' ', words, start, length));

    return sequences;
  }

  private static string[] SplitIntoWords(string? name)
  {
    if (string.IsNullOrWhiteSpace(name)) return [];

    var builder = new StringBuilder(name.Length);
    foreach (var symbol in name)
    {
      if (char.IsLetterOrDigit(symbol)) builder.Append(char.ToLowerInvariant(symbol));
      // Apostrophes are dropped instead of splitting the word, so "Assassin's" equals "Assassins".
      else if (symbol is not ('\'' or '’' or '`')) builder.Append(' ');
    }

    return builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
  }
}
