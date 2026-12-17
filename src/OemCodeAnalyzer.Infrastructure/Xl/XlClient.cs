using System.Globalization;
using cdn_api;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Infrastructure.Configuration;
using Api = cdn_api.cdn_api;

namespace OemCodeAnalyzer.Infrastructure.Xl;

/// <summary>
/// Comarch ERP XL API 2025.1 (cdn_api20251.net) implementation of <see cref="IXlClient"/>.
/// Every call is marshalled to <see cref="XlApiThread"/>, so XL windows never freeze the application window.
/// </summary>
internal sealed class XlClient(IOptions<XlOptions> options, ErpContext context, ILogger<XlClient> logger) : IXlClient, IDisposable
{
    /// <summary>Version of the XL API structures used by this client.</summary>
    private const int ApiVersion = 20251;

    /// <summary>GIDTyp of a product card.</summary>
    private const int ProductType = 16;

    /// <summary>GIDTyp of a contractor card.</summary>
    private const int ContractorType = 32;

    /// <summary>GIDTyp of a product group.</summary>
    private const int ProductGroupType = -16;

    /// <summary>Contractor class of a supplier in TwrDost (KlasaKnt), as used by the previous version.</summary>
    private const int SupplierClass = 8;

    private readonly XlApiThread _thread = new();
    private readonly XlOptions _options = options.Value;
    private int _sessionId;

    public Task<XlSessionInfo> LoginAsync(CancellationToken cancellationToken = default) => _thread.InvokeAsync(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();

        var version = ApiVersion;
        if (Api.XLSprawdzWersje(ref version) != 0)
        {
            throw new XlApiException($"Zainstalowana wersja Comarch ERP XL nie obsługuje API w wersji {ApiVersion}.");
        }

        var login = new XLLoginInfo_20251
        {
            Wersja = ApiVersion,
            ProgramID = _options.ProgramId,
            Winieta = -1,
            Baza = NullIfEmpty(_options.Database),
            OpeIdent = NullIfEmpty(_options.Operator),
            OpeHaslo = NullIfEmpty(_options.Password),
        };

        var sessionId = 0;
        var result = Api.XLLogin(login, ref sessionId);
        if (result != 0 || sessionId == 0)
        {
            throw new XlApiException($"Nie zalogowano do Comarch ERP XL: {DescribeLoginError(result)} (kod {result}).", result);
        }

        _sessionId = sessionId;

        var connection = new XLPolaczenieInfo_20251 { Wersja = ApiVersion };
        result = Api.XLPolaczenie(connection);
        if (result != 0)
        {
            LogoutCore();
            throw new XlApiException($"Nie udało się odczytać parametrów połączenia z bazą XL (kod {result}).", result);
        }

        var server = connection.Port > 0 ? $"{connection.Serwer},{connection.Port}" : connection.Serwer;
        logger.LogInformation("Logged in to XL as {Operator}, database {Database} on {Server}", login.OpeIdent, connection.Baza, server);

        return new XlSessionInfo(sessionId, login.OpeIdent ?? string.Empty, server, connection.Baza);
    });

    public Task LogoutAsync() => _thread.InvokeAsync(LogoutCore);

    public Task ShowProductAsync(int productId) => _thread.InvokeAsync(() =>
    {
        var info = NewGidInfo(productId);
        int result;
        using (XlWindowMaximizer.WatchCurrentThread())
        {
            result = Api.XLUruchomFormatkeWgGID(info);
        }

        if (result != 0)
        {
            throw new XlApiException($"Nie udało się otworzyć karty towaru w Comarch ERP XL (kod {result}).", result);
        }
    });

    public Task<int?> PickProductAsync() => PickAsync(ProductType, "listy towarów");

    public Task<int?> PickContractorAsync() => PickAsync(ContractorType, "listy kontrahentów");

    public Task<int?> PickProductGroupAsync() => PickAsync(ProductGroupType, "drzewa grup towarowych");

    public Task<XlProductCardResult> CreateProductAsync(XlProductCard card) => _thread.InvokeAsync(() =>
    {
        var info = new XLTowarInfo_20251
        {
            Wersja = ApiVersion,
            Typ = 1, // 1 = goods
            Kod = card.Code,
            Nazwa = card.Name,
            PCN = card.PcnCode,
            TwGTyp = ProductGroupType,
            TwGFirma = context.CompanyId,
            TwGNumer = card.GroupId,
        };

        // XL may require an EAN - otherwise it shows a modal "Brak numeru EAN" window and the card is not saved.
        if (card.EanRange > 0)
        {
            var ean = new XLEANInfo_20251 { Wersja = ApiVersion, Zakres = card.EanRange };
            var eanResult = Api.XLGenerujEAN(ean);
            if (eanResult != 0 || string.IsNullOrWhiteSpace(ean.EAN))
            {
                throw new XlApiException($"nie udało się wygenerować kodu EAN z zakresu {card.EanRange} (kod {eanResult})", eanResult);
            }

            info.EAN = ean.EAN.Trim();
        }

        var productHandle = 0;
        var result = Api.XLNowyTowar(_sessionId, ref productHandle, info);
        if (result != 0)
        {
            // Same handling as in the other XL add-ons: an opened card is always closed before reporting the error.
            if (productHandle != 0)
            {
                var closed = Api.XLZamknijTowar(productHandle, new XLZamkniecieTowaruInfo_20251 { Wersja = ApiVersion });
                logger.LogWarning("XLNowyTowar failed with {Result}, card closed with {CloseResult}", result, closed);
            }

            throw new XlApiException(DescribeError(XlFunction.NewProduct, result), result);
        }

        var closeResult = Api.XLZamknijTowar(productHandle, new XLZamkniecieTowaruInfo_20251 { Wersja = ApiVersion });
        if (closeResult != 0)
        {
            throw new XlApiException($"nie udało się zapisać karty ({DescribeError(XlFunction.CloseProduct, closeResult)})", closeResult);
        }

        // The supplier is added to the saved card; the API takes the session id (not the card handle).
        var supplier = new XLTwDInfo_20251
        {
            Wersja = ApiVersion,
            KlasaKnt = SupplierClass,
            TwrTyp = ProductType,
            TwrNumer = info.GIDNumer,
            TwrKod = card.Code,
            KntTyp = ContractorType,
            KntNumer = card.SupplierId,
            KodKnt = card.SupplierCode,
            Waluta = card.Currency,
            Cena = card.PurchasePrice?.ToString("0.####", CultureInfo.InvariantCulture) ?? string.Empty,
        };
        var supplierResult = Api.XLDodajDostawce(_sessionId, supplier);
        var supplierError = supplierResult == 0 ? null : $"kod błędu {supplierResult}";

        logger.LogInformation("XL product card {Code} created (product {ProductId}, supplier result {SupplierResult})", card.Code, info.GIDNumer, supplierResult);
        return new XlProductCardResult(supplierError);
    });

    public void Dispose()
    {
        try
        {
            if (_sessionId != 0)
            {
                _thread.InvokeAsync(LogoutCore).Wait(TimeSpan.FromSeconds(10));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "XL logout failed");
        }
        finally
        {
            _thread.Dispose();
        }
    }

    private XLGIDGrupaInfo_20251 NewGidInfo(int productId, int gidType = ProductType) => new()
    {
        Wersja = ApiVersion,
        GIDTyp = gidType,
        GIDFirma = context.CompanyId,
        GIDNumer = productId,
        GIDLp = 0,
    };

    private Task<int?> PickAsync(int gidType, string what) => _thread.InvokeAsync<int?>(() =>
    {
        // GIDNumer = -1 opens the list in selection mode; the chosen object is returned in the structure.
        var info = NewGidInfo(-1, gidType);
        var result = Api.XLUruchomFormatkeWgGID(info);
        if (result != 0)
        {
            throw new XlApiException($"Nie udało się otworzyć {what} w Comarch ERP XL (kod {result}).", result);
        }

        return info.GIDNumer > 0 ? info.GIDNumer : null;
    });

    /// <summary>Returns the XL description of an API error (XLOpisBledu).</summary>
    private static string DescribeError(XlFunction function, int errorCode)
    {
        var info = new XLKomunikatInfo_20251 { Wersja = ApiVersion, Funkcja = (int)function, Blad = errorCode, Tryb = 0 };
        var description = Api.XLOpisBledu(info) == 0 ? info.OpisBledu?.Trim() : null;
        return string.IsNullOrEmpty(description) ? $"kod błędu {errorCode}" : $"{description} (kod {errorCode})";
    }

    private void LogoutCore()
    {
        if (_sessionId == 0)
        {
            return;
        }

        var result = Api.XLLogout(_sessionId);
        logger.LogInformation("Logged out from XL (result {Result})", result);
        _sessionId = 0;
    }

    /// <summary>Meaning of XLLogin result codes (from the XL API documentation).</summary>
    private static string DescribeLoginError(int code) => code switch
    {
        -9 => "operator nie jest podpięty do żadnego centrum",
        -8 => "nie podano nazwy bazy",
        -7 => "baza nie jest zarejestrowana w systemie",
        -6 => "nie podano hasła lub operatora",
        -5 => "nieprawidłowe hasło",
        -4 => "konto operatora jest zablokowane",
        -1 => "niepoprawna wersja API",
        0 => "nie wybrano bazy lub zamknięto okno logowania",
        1 => "inicjalizacja nie powiodła się",
        2 => "program jest już uruchomiony na tym komputerze dla tego operatora",
        3 => "operator jest już zalogowany na innym komputerze i nie ma prawa do wielokrotnego logowania",
        5 => "operator nie ma prawa do wielokrotnego logowania (sesje terminalowe)",
        61 => "błąd zakładania nowej sesji",
        _ => "nieznany błąd",
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>XL API function numbers used by XLOpisBledu.</summary>
    private enum XlFunction
    {
        NewProduct = 26,
        CloseProduct = 28,
    }
}
