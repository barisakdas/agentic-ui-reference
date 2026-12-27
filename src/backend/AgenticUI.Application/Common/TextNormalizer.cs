using System.Globalization;
using System.Text;

namespace AgenticUI.Application.Common;

public static class TextNormalizer
{
    /// <summary>Folds case and diacritics, so "ŞARJ", "şarj" and "sarj" all match.</summary>
    public static string Fold(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            result.Append(c == 'ı' ? 'i' : char.ToLowerInvariant(c));
        }
        return result.ToString();
    }
}
