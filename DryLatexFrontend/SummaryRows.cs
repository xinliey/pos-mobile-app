namespace DryLatexApp
{
    // One line of a totals table: name | bills | kg | baht.
    // Used by the report page (ขี้ยางแยกตามชนิด) and the history tab's summary, so both look the same.
    public static class SummaryRows
    {
        public static Grid Row(string name, int count, decimal weight, decimal amount, bool bold = false, double fontSize = 20)
        {
            var grid = new Grid
            {
                ColumnSpacing = 10,
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(3, GridUnitType.Star)),   // money is the longest text
                },
            };

            grid.Add(Cell(name, bold, TextAlignment.Start, fontSize), 0);
            grid.Add(Cell($"{count} บิล", bold, TextAlignment.End, fontSize), 1);
            grid.Add(Cell($"{ReportText.Weight(weight)} กก", bold, TextAlignment.End, fontSize), 2);
            grid.Add(Cell(ReportText.Money(amount), bold, TextAlignment.End, fontSize), 3);
            return grid;
        }

        public static BoxView Line() => new BoxView { HeightRequest = 1, Color = Colors.LightGray };

        private static Label Cell(string text, bool bold, TextAlignment align, double fontSize) => new Label
        {
            Text = text,
            FontSize = fontSize,
            LineBreakMode = LineBreakMode.NoWrap,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            HorizontalTextAlignment = align,
        };
    }
}
