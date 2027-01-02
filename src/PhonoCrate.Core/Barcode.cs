namespace PhonoCrate.Core;

/// <summary>Die Nummer unter dem Strichcode einer CD: 13 Ziffern in Europa, 12 in Amerika.</summary>
public static class Barcode
{
    /// <returns>Nur die Ziffern, oder null, wenn Länge oder Prüfziffer nicht stimmen.</returns>
    public static string? Parse(string text)
    {
        var digits = new string([.. text.Where(c => !char.IsWhiteSpace(c) && c != '-')]);
        if (digits.Length is not (12 or 13) || !digits.All(char.IsAsciiDigit) || digits.All(c => c == '0')) return null;
        // Von rechts zählt jede zweite Ziffer dreifach, die Summe samt Prüfziffer geht durch zehn auf.
        return digits.Reverse().Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10 == 0 ? digits : null;
    }
}
