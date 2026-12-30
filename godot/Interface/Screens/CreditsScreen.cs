using System.IO;
using System.Linq;

// CREDITS.txt in three columns: each work with its first line as a heading.
internal sealed class CreditsScreen(Menu menu) : Screen(menu)
{
    private const float High = 19, Column = 496;
    private static readonly string[][] works = Read();

    private static string[][] Read()
    {
        using var reader = new StreamReader(typeof(CreditsScreen).Assembly.GetManifestResourceStream("credits")!);
        return [.. reader.ReadToEnd().ReplaceLineEndings("\n").Trim().Split("\n\n").Select(work => work.Split('\n'))];
    }

    public override void Build() => Capsules(Right - 130, Bottom - Menu.High, ("Back", "", Menu.Leave));

    public override void Behind(float depth)
    {
        float x = Left, y = Top;
        foreach (var work in works)
        {
            if (y + High * work.Length > Bottom) (x, y) = (x + Column, Top);
            for (int i = 0; i < work.Length; i++, y += High) Paint.Fit(work[i], x, y, i == 0 ? 17 : 14, i == 0 ? Palette.White : Palette.Dim, Column - 24, i == 0 ? Painter.Name : Painter.Body);
            y += 11;
        }
    }
}
