namespace OemCodeAnalyzer.Infrastructure.Sql;

/// <summary>
/// SQL used by the repositories. All queries except <see cref="InsertOemNumbers"/> are read-only and run with READ UNCOMMITTED
/// (equivalent of the NOLOCK hints used by XL add-ons) so they never block ERP users.
/// Lists of ids/codes are passed as a single JSON parameter, so one round trip serves any number of rows.
/// Values are always passed as parameters (the previous version concatenated OEM numbers into the SQL text,
/// so a code with an apostrophe broke the query and the error was silently ignored).
/// </summary>
internal static class SqlQueries
{
    /// <summary>Placeholder replaced with the (validated) name of the B2B database.</summary>
    public const string B2bDatabasePlaceholder = "{B2B}";

    private const string ReadUncommitted = "SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;";

    /// <summary>
    /// OEM texts of all active products: CDN.OEM (code, name and OEM numbers) and the additional OEM numbers
    /// in dbo.TwrKodyOem - the same sources the previous per-row "LIKE '%oem%'" query used.
    /// </summary>
    public const string OemIndexEntries = ReadUncommitted + """
        SELECT CAST(o.ID AS int) AS ProductId, CAST(o.OEM AS nvarchar(max)) AS Text
        FROM CDN.OEM o
        WHERE o.OEM IS NOT NULL
          AND EXISTS (SELECT 1 FROM CDN.TwrKarty t WHERE t.Twr_GIDNumer = o.ID AND t.Twr_Archiwalny = 0)
        UNION ALL
        SELECT CAST(k.TKO_TwrNumer AS int), CAST(k.TKO_Oem AS nvarchar(max))
        FROM dbo.TwrKodyOem k
        WHERE k.TKO_Oem IS NOT NULL
          AND EXISTS (SELECT 1 FROM CDN.TwrKarty t WHERE t.Twr_GIDNumer = k.TKO_TwrNumer AND t.Twr_Archiwalny = 0);
        """;

    /// <summary>
    /// Details of the active products given as a JSON array of ids (@ids): stock in the main warehouse (1) and the
    /// latest purchase - import invoice (FAI, 3344), purchase invoice (FZ, 1521) or, for goods made in-house,
    /// internal receipt (PW, 1617) from the production contractor (@productionSupplier) - with its price, currency and supplier.
    /// </summary>
    public const string ProductDetails = ReadUncommitted + """
        DECLARE @productionId int = (SELECT TOP (1) Knt_GIDNumer FROM CDN.KntKarty WHERE Knt_Akronim = @productionSupplier);
        DECLARE @i TABLE (Id int PRIMARY KEY);
        INSERT INTO @i (Id) SELECT DISTINCT CAST(j.[value] AS int) FROM OPENJSON(@ids) j;

        WITH
        -- Latest PW of every product, computed for the whole batch at once: as a third branch of the APPLY below
        -- it made the query ~100x slower (SQL Server walked all PW of the production contractor for every product).
        pw AS (
            SELECT e.TrE_TwrNumer AS Id, CAST(e.TrE_Cena AS decimal(15, 4)) AS Price, e.TrE_Waluta AS Currency,
                   n.TrN_KntNumer AS SupplierId, n.TrN_Data2 AS IssueDate, n.TrN_GIDNumer AS DocumentId,
                   ROW_NUMBER() OVER (PARTITION BY e.TrE_TwrNumer ORDER BY n.TrN_Data2 DESC, n.TrN_GIDNumer DESC) AS RowNo
            FROM CDN.TraNag n
            JOIN CDN.TraElem e ON e.TrE_GIDTyp = n.TrN_GIDTyp AND e.TrE_GIDNumer = n.TrN_GIDNumer
            WHERE n.TrN_GIDTyp = 1617 AND n.TrN_KntNumer = @productionId AND e.TrE_TwrNumer IN (SELECT Id FROM @i))
        SELECT
            t.Twr_GIDNumer,
            t.Twr_Kod,
            t.Twr_Nazwa,
            CAST(ISNULL(s.Stock, 0) AS decimal(15, 4)) AS Stock,
            l.Price,
            ISNULL(l.Currency, '') AS Currency,
            ISNULL(k.Knt_Akronim, '') AS Supplier,
            CAST(ISNULL(o.Quantity, 0) AS decimal(15, 4)) AS Ordered,
            ISNULL(o.Documents, '') AS OrderedDocuments
        FROM @i i
        JOIN CDN.TwrKarty t ON t.Twr_GIDNumer = i.Id AND t.Twr_Archiwalny = 0
        OUTER APPLY (
            SELECT SUM(z.TwZ_IlMag) AS Stock
            FROM CDN.TwrZasoby z
            WHERE z.TwZ_TwrNumer = t.Twr_GIDNumer AND z.TwZ_MagNumer = 1) s
        OUTER APPLY (
            SELECT TOP (1) x.Price, x.Currency, x.SupplierId, x.IssueDate, x.DocumentId
            FROM (
                SELECT CAST(e.ImE_Cena AS decimal(15, 4)) AS Price, n.ImN_Waluta AS Currency, n.ImN_KntNumer AS SupplierId,
                       n.ImN_DataWystawienia AS IssueDate, n.ImN_GIDNumer AS DocumentId
                FROM CDN.ImpElem e
                JOIN CDN.ImpNag n ON n.ImN_GIDNumer = e.ImE_GIDNumer
                WHERE e.ImE_TwrNumer = t.Twr_GIDNumer AND n.ImN_GIDTyp = 3344
                UNION ALL
                SELECT CAST(e.TrE_Cena AS decimal(15, 4)), e.TrE_Waluta, n.TrN_KntNumer,
                       n.TrN_Data2, n.TrN_GIDNumer
                FROM CDN.TraElem e
                JOIN CDN.TraNag n ON n.TrN_GIDTyp = e.TrE_GIDTyp AND n.TrN_GIDNumer = e.TrE_GIDNumer
                WHERE e.TrE_TwrNumer = t.Twr_GIDNumer AND e.TrE_GIDTyp = 1521) x
            ORDER BY x.IssueDate DESC, x.DocumentId DESC) p
        -- Active purchase orders (ZZ, 1152) - confirmed (3) or in realisation (5): the quantity still to be delivered,
        -- from their reservations "ordered from supplier" (2592), as on the Orders tab of the XL product card.
        OUTER APPLY (
            SELECT SUM(r.Rez_Ilosc - r.Rez_Zrealizowano) AS Quantity,
                   STRING_AGG(CAST(CONCAT('ZZ-', n.ZaN_ZamNumer, '/', RIGHT(CONCAT('0', n.ZaN_ZamRok % 100), 2),
                                          CASE WHEN n.ZaN_ZamSeria <> '' THEN CONCAT('/', n.ZaN_ZamSeria) END, ': ',
                                          CAST(CAST(r.Rez_Ilosc - r.Rez_Zrealizowano AS decimal(15, 2)) AS varchar(20)), '  ·  ',
                                          CONVERT(char(10), DATEADD(day, r.Rez_DataRealizacji, '18001228'), 23)) AS nvarchar(max)),
                              CHAR(10)) WITHIN GROUP (ORDER BY r.Rez_DataRealizacji, n.ZaN_GIDNumer) AS Documents
            FROM CDN.Rezerwacje r
            JOIN CDN.ZamNag n ON n.ZaN_GIDNumer = r.Rez_ZrdNumer AND n.ZaN_ZamTyp = 1152 AND n.ZaN_Stan IN (3, 5)
            WHERE r.Rez_TwrNumer = t.Twr_GIDNumer AND r.Rez_GIDTyp = 2592 AND r.Rez_ZrdTyp = 960
              AND r.Rez_Ilosc > r.Rez_Zrealizowano) o
        LEFT JOIN pw ON pw.Id = t.Twr_GIDNumer AND pw.RowNo = 1
        -- The later of the latest invoice (FZ/FAI) and the latest PW from the production contractor.
        CROSS APPLY (
            SELECT TOP (1) y.Price, y.Currency, y.SupplierId
            FROM (
                SELECT p.Price, p.Currency, p.SupplierId, p.IssueDate, p.DocumentId WHERE p.IssueDate IS NOT NULL
                UNION ALL
                SELECT pw.Price, pw.Currency, pw.SupplierId, pw.IssueDate, pw.DocumentId WHERE pw.IssueDate IS NOT NULL
                UNION ALL
                SELECT NULL, NULL, NULL, -1, -1) y
            ORDER BY y.IssueDate DESC, y.DocumentId DESC) l
        LEFT JOIN CDN.KntKarty k ON k.Knt_GIDNumer = l.SupplierId
        OPTION (RECOMPILE);
        """;

    /// <summary>
    /// Number of distinct B2B customers who searched for each OEM number from the JSON array @codes
    /// in the period [@from, @to). Comparison uses the collation of the XL database (case-insensitive).
    /// </summary>
    public const string SearchCounts = ReadUncommitted + """
        SELECT c.Code, COUNT(DISTINCT w.R_SRC_KntID) AS Searches
        FROM (SELECT DISTINCT j.Code FROM OPENJSON(@codes) WITH (Code nvarchar(400) '$') j) c
        JOIN {B2B}.ldd.RptWyszukiwanie w ON w.R_SRC_Zapytanie = c.Code COLLATE DATABASE_DEFAULT
        WHERE w.R_SRC_Data >= @from AND w.R_SRC_Data < @to
        GROUP BY c.Code;
        """;

    /// <summary>Clicks of a product card (@id) on the B2B platform since @from, grouped like in the previous version.</summary>
    public const string ProductClicks = ReadUncommitted + """
        SELECT
            CAST(r.R_TWR_Data AS date) AS ClickDate,
            ISNULL(k.Knt_Akronim, '') AS Customer,
            ISNULL(o.KnS_Nazwa, '') AS Person,
            ISNULL(r.R_TWR_Zapytanie, '') AS Phrase,
            COUNT(*) AS Clicks
        FROM {B2B}.ldd.RptTowary r
        JOIN CDN.TwrKarty t ON t.Twr_GIDNumer = r.R_TWR_TwrID AND t.Twr_Archiwalny = 0 AND t.Twr_WCenniku = 1
        LEFT JOIN CDN.KntKarty k ON k.Knt_GIDNumer = r.R_TWR_KntID
        LEFT JOIN CDN.KntOsoby o ON o.KnS_KntNumer = r.R_TWR_KntID AND o.KnS_KntLp = r.R_TWR_KntLP
        WHERE r.R_TWR_TwrID = @id AND r.R_TWR_Data >= @from
        GROUP BY CAST(r.R_TWR_Data AS date), k.Knt_Akronim, o.KnS_Nazwa, r.R_TWR_Zapytanie
        ORDER BY ClickDate DESC, Clicks DESC;
        """;

    /// <summary>XL company id (GIDFirma) required by the XL windows.</summary>
    public const string CompanyId = ReadUncommitted + """
        SELECT TOP (1) t.Twr_GIDFirma FROM CDN.TwrKarty t;
        """;

    /// <summary>Contractors with the "Producent" attribute (AtK_ID 249) set to TAK - the previous "Dostawcy" window.</summary>
    public const string Producers = ReadUncommitted + """
        SELECT k.Knt_GIDNumer, k.Knt_Akronim, k.Knt_Nazwa1
        FROM CDN.KntKarty k
        JOIN CDN.Atrybuty a ON a.Atr_ObiNumer = k.Knt_GIDNumer AND a.Atr_ObiTyp = 32 AND a.Atr_ObiSubLp = 0 AND a.Atr_AtkId = 249
        WHERE a.Atr_Wartosc = 'TAK' AND k.Knt_Archiwalny = 0
        ORDER BY k.Knt_Nazwa1, k.Knt_Akronim;
        """;

    public const string Contractor = ReadUncommitted + """
        SELECT k.Knt_GIDNumer, k.Knt_Akronim, k.Knt_Nazwa1 FROM CDN.KntKarty k WHERE k.Knt_GIDNumer = @id;
        """;

    /// <summary>Product group with its full path ("1.1 TECHNIKA ZBIORU/HEDERY/...").</summary>
    public const string ProductGroup = ReadUncommitted + """
        SELECT g.TwG_GIDNumer, CDN.TwrGrupaPelnaNazwa(g.TwG_GIDNumer) AS Path
        FROM CDN.TwrGrupy g
        WHERE g.TwG_GIDTyp = -16 AND g.TwG_GIDNumer = @id;
        """;

    /// <summary>Product with the given code; reads committed data because it runs right after XL saved a new card.</summary>
    public const string ProductIdByCode = """
        SELECT TOP (1) t.Twr_GIDNumer FROM CDN.TwrKarty t WHERE t.Twr_Kod = @code ORDER BY t.Twr_Archiwalny, t.Twr_GIDNumer;
        """;

    /// <summary>Inserts the OEM numbers from the JSON array @oems ({code, producerId, search, show}) for product @productId.</summary>
    public const string InsertOemNumbers = """
        INSERT INTO dbo.TwrKodyOEM (TKO_TwrNumer, TKO_KntNumer, TKO_Oem, TKO_SzukajB2B, TKO_PokazB2B, TKO_IloscWyszukiwan)
        SELECT @productId, j.ProducerId, j.Code, j.Search, j.Show, 0
        FROM OPENJSON(@oems) WITH (
            Code varchar(50) '$.code',
            ProducerId int '$.producerId',
            Search tinyint '$.search',
            Show tinyint '$.show') j;
        """;

    /// <summary>
    /// Picture attachments of a product card (at most 8). Attachments over 15 MB (stored or uncompressed) are skipped:
    /// the application is a 32-bit process and such a file is a scan or a document, not a product photo.
    /// </summary>
    public const string ProductImages = ReadUncommitted + """
        SELECT TOP (8) b.DAB_Dane, b.DAB_Rozmiar
        FROM CDN.DaneObiekty o
        JOIN CDN.DaneBinarne b ON b.DAB_ID = o.DAO_DABId
        WHERE o.DAO_ObiTyp = 16 AND o.DAO_ObiNumer = @id
          AND b.DAB_Rozszerzenie IN ('bmp', 'jpeg', 'jpg', 'png')
          AND DATALENGTH(b.DAB_Dane) <= 15728640 AND b.DAB_Rozmiar <= 15728640
        ORDER BY b.DAB_ID;
        """;
}
