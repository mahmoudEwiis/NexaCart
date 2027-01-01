using System.Globalization;
using ClosedXML.Excel;
using NexaCart.Application.Insights;

namespace NexaCart.Infrastructure.Insights;

/// <summary>All rows of a report, in one language. Both the page and the file are made from it.</summary>
internal sealed class ReportTable(bool arabic, string title, Period? period)
{
    private const int MaxSheetNameLength = 31;

    private readonly List<ReportColumn> _columns = [];
    private readonly List<bool> _hasTotal = [];

    public string Title => title;
    public Period? Period => period;
    public IReadOnlyList<ReportColumn> Columns => _columns;
    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; private set; } = [];

    /// <summary>What every row is about.</summary>
    public IReadOnlyList<string?> Keys { get; private set; } = [];

    /// <summary>Only when the report is about sales. The oldest first.</summary>
    public IReadOnlyList<DailySales>? Days { get; init; }

    public ReportTable Text(string english, string inArabic) =>
        Add(english, inArabic, ReportColumnType.Text, hasTotal: false);

    public ReportTable Day(string english, string inArabic) =>
        Add(english, inArabic, ReportColumnType.Day, hasTotal: false);

    public ReportTable Number(string english, string inArabic) =>
        Add(english, inArabic, ReportColumnType.Number, hasTotal: true);

    public ReportTable Money(string english, string inArabic, bool hasTotal = true) =>
        Add(english, inArabic, ReportColumnType.Money, hasTotal);

    /// <param name="items">One for every row.</param>
    /// <param name="keyOf">What the row is about.</param>
    /// <param name="cellsOf">One cell for every column, in their order.</param>
    public ReportTable Fill<T>(IReadOnlyList<T> items, Func<T, object?> keyOf, Func<T, object?[]> cellsOf)
    {
        Keys = [.. items.Select(item => keyOf(item)?.ToString())];
        Rows = [.. items.Select(cellsOf)];
        return this;
    }

    public IReadOnlyList<object?> GetTotals() =>
    [
        .. _columns.Select((column, index) => !_hasTotal[index]
            ? null
            : column.Type == ReportColumnType.Money
                ? Rows.Sum(row => (decimal)row[index]!)
                : (object)Rows.Sum(row => (long)(int)row[index]!))
    ];

    public byte[] ToExcel()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(title.Length > MaxSheetNameLength ? title[..MaxSheetNameLength] : title);
        sheet.RightToLeft = arabic;

        for (var index = 0; index < _columns.Count; index++)
        {
            var column = sheet.Column(index + 1);
            var (width, format) = _columns[index].Type switch
            {
                ReportColumnType.Day => (14, "yyyy-mm-dd"),
                ReportColumnType.Number => (14, "#,##0"),
                ReportColumnType.Money => (18, "#,##0.00"),
                _ => (30, "@")
            };
            column.Width = width;
            column.Style.NumberFormat.Format = format;
            sheet.Cell(1, index + 1).Value = _columns[index].Title;
        }

        for (var row = 0; row < Rows.Count; row++)
        {
            Write(sheet, row + 2, Rows[row]);
        }

        var header = sheet.Range(1, 1, 1, _columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Alignment.WrapText = true;
        sheet.SheetView.FreezeRows(1);
        // Without the totals, so sorting leaves them at the end.
        sheet.Range(1, 1, Rows.Count + 1, _columns.Count).SetAutoFilter();

        if (Rows.Count > 0 && _hasTotal.Contains(true))
        {
            var last = Rows.Count + 2;
            Write(sheet, last, GetTotals());
            // As a text, because the first column can be a day.
            var label = sheet.Cell(last, 1);
            label.Style.NumberFormat.Format = "@";
            label.Value = arabic ? "الإجمالي" : "Total";
            var totals = sheet.Range(last, 1, last, _columns.Count);
            totals.Style.Font.Bold = true;
            totals.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        }

        using var content = new MemoryStream();
        workbook.SaveAs(content);
        return content.ToArray();
    }

    private static void Write(IXLWorksheet sheet, int row, IReadOnlyList<object?> cells)
    {
        for (var index = 0; index < cells.Count; index++)
        {
            // A text stays a text, also when it looks like a formula.
            sheet.Cell(row, index + 1).Value = cells[index] switch
            {
                null => Blank.Value,
                DateOnly day => day.ToDateTime(TimeOnly.MinValue),
                int number => number,
                long number => number,
                decimal amount => amount,
                var text => Convert.ToString(text, CultureInfo.InvariantCulture)
            };
        }
    }

    private ReportTable Add(string english, string inArabic, ReportColumnType type, bool hasTotal)
    {
        _columns.Add(new ReportColumn(arabic ? inArabic : english, type));
        _hasTotal.Add(hasTotal);
        return this;
    }
}
