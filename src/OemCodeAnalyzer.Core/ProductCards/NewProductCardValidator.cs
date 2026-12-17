namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>Checks a <see cref="NewProductCard"/> before anything is sent to XL. Limits follow the XL database columns.</summary>
public static class NewProductCardValidator
{
    public const int CodeMaxLength = 40;
    public const int NameMaxLength = 255;
    public const int PcnMaxLength = 10;
    public const int OemMaxLength = 50;
    public const int CurrencyLength = 3;

    /// <summary>Returns the problems found (empty when the card can be created).</summary>
    public static IReadOnlyList<string> Validate(NewProductCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        var errors = new List<string>();

        Required(errors, card.Code, "kod towaru", CodeMaxLength);
        Required(errors, card.Name, "nazwę towaru", NameMaxLength);
        Required(errors, card.PcnCode, "kod PCN", PcnMaxLength);

        if (card.Group is null)
        {
            errors.Add("Wybierz grupę towarową.");
        }

        if (card.Supplier is null)
        {
            errors.Add("Wybierz dostawcę.");
        }

        if (string.IsNullOrWhiteSpace(card.SupplierCode))
        {
            errors.Add("Brak kodu dostawcy.");
        }

        if (card.Currency.Trim().Length != CurrencyLength)
        {
            errors.Add("Wybierz walutę dostawcy (3-literowy symbol, np. EUR).");
        }

        if (card.PurchasePrice is < 0)
        {
            errors.Add("Cena zakupu nie może być ujemna.");
        }

        var empty = card.Oems.Count(o => string.IsNullOrWhiteSpace(o.Code));
        if (empty > 0)
        {
            errors.Add("Uzupełnij albo usuń puste numery OEM.");
        }

        var tooLong = card.Oems.FirstOrDefault(o => o.Code.Trim().Length > OemMaxLength);
        if (tooLong is not null)
        {
            errors.Add($"Numer OEM {tooLong.Code} jest dłuższy niż {OemMaxLength} znaków.");
        }

        var duplicates = card.Oems.Where(o => !string.IsNullOrWhiteSpace(o.Code))
                                  .GroupBy(o => o.Code.Trim(), StringComparer.OrdinalIgnoreCase)
                                  .Where(g => g.Count() > 1)
                                  .Select(g => g.Key)
                                  .ToList();
        if (duplicates.Count > 0)
        {
            errors.Add($"Powtórzone numery OEM: {string.Join(", ", duplicates)}.");
        }

        return errors;
    }

    private static void Required(List<string> errors, string value, string what, int maxLength)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            errors.Add($"Wpisz {what}.");
        }
        else if (trimmed.Length > maxLength)
        {
            errors.Add($"Pole „{what}” może mieć najwyżej {maxLength} znaków (wpisano {trimmed.Length}).");
        }
    }
}
