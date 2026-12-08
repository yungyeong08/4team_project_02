using UnityEngine;

/// <summary>Paper-and-wood treatment shared by the two shops, separate from the rest of the HUD.</summary>
internal static class FishingShopPanelTheme
{
    private static readonly Color Paper = new(.973f, .918f, .800f);
    private static readonly Color Canvas = new(.913f, .835f, .698f);
    private static readonly Color Cream = new(1f, .960f, .860f);
    private static readonly Color Ink = new(.245f, .151f, .106f);
    private static readonly Color Caption = new(.414f, .285f, .205f);
    private static readonly Color Wood = new(.353f, .216f, .145f);
    private static readonly Color Border = new(.672f, .495f, .342f);
    private static readonly Color GoldInk = new(.430f, .250f, .080f);
    private static readonly Color Olive = new(.755f, .803f, .600f);
    private static readonly Color Idle = new(.885f, .831f, .732f);
    private static GUIStyle title, heading, body, small, centered, button;

    private static void EnsureStyles()
    {
        if (title != null && title.font == FishingUiTheme.Title.font) return;
        title = new GUIStyle(FishingUiTheme.Title) { alignment = TextAnchor.MiddleLeft, fontSize = 29 };
        heading = new GUIStyle(FishingUiTheme.Heading) { alignment = TextAnchor.MiddleLeft, fontSize = 21 };
        body = new GUIStyle(FishingUiTheme.Body) { alignment = TextAnchor.MiddleLeft, fontSize = 19 };
        small = new GUIStyle(FishingUiTheme.Small) { alignment = TextAnchor.MiddleLeft, fontSize = 16 };
        centered = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        button = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
    }

    private static void Box(Rect rect, Color fill, Color edge, float thickness = 1)
    {
        FishingUiTheme.DrawFlatRect(rect, edge);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + thickness, rect.y + thickness,
            rect.width - 2 * thickness, rect.height - 2 * thickness), fill);
    }

    private static void Text(Rect rect, string value, GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.active.textColor = color;
        style.focused.textColor = color;
        GUI.Label(rect, value, style);
    }

    public static Rect Window(float screenWidth, float screenHeight, float width, float height)
    {
        EnsureStyles();
        FishingUiTheme.DrawFlatRect(new Rect(0, 0, screenWidth, screenHeight), new Color(.17f, .12f, .08f, .46f));
        width = Mathf.Min(width, screenWidth - 32);
        height = Mathf.Min(height, screenHeight - 32);
        Rect panel = new((screenWidth - width) * .5f, (screenHeight - height) * .5f, width, height);
        FishingUiTheme.DrawFlatRect(new Rect(panel.x + 5, panel.y + 6, panel.width, panel.height), new Color(.16f, .10f, .07f, .4f));
        Box(panel, Paper, Wood, 4);
        Box(new Rect(panel.x + 5, panel.y + 5, panel.width - 10, panel.height - 10), Paper, Border);
        return panel;
    }

    public static bool Header(Rect panel, string name, string instruction, int balance)
    {
        Rect band = new(panel.x + 5, panel.y + 5, panel.width - 10, 50);
        FishingUiTheme.DrawFlatRect(band, Wood);
        FishingUiTheme.DrawFlatRect(new Rect(band.x, band.yMax - 2, band.width, 2), Border);
        Text(new Rect(panel.x + 24, band.y, panel.width - 90, band.height), name, title, Cream);
        Rect money = new(panel.x + 20, panel.y + 66, 128, 30);
        Box(money, Cream, Border);
        Text(new Rect(money.x + 9, money.y, money.width - 18, money.height), $"{balance:N0} G", body, GoldInk);
        Text(new Rect(money.xMax + 13, money.y, panel.xMax - money.xMax - 31, money.height), instruction, small, Caption);
        return Button(new Rect(panel.xMax - 48, panel.y + 14, 34, 31), "×");
    }

    public static Rect List(Rect panel, float footer)
    {
        Rect well = new(panel.x + 20, panel.y + 106, panel.width - 40, panel.height - 106 - footer);
        Box(well, Canvas, Border);
        return new Rect(well.x + 5, well.y + 5, well.width - 10, well.height - 10);
    }

    public static void Row(Rect rect, Color rarity, bool selected = false)
    {
        Color surface = selected ? new Color(.938f, .933f, .780f) : Cream;
        Box(rect, surface, selected ? new Color(.465f, .510f, .310f) : Border, selected ? 2 : 1);
        FishingUiTheme.DrawFlatRect(new Rect(rect.x + 2, rect.y + 2, 3, rect.height - 4), Color.Lerp(rarity, Wood, .28f));
    }

    public static void Icon(Rect rect, Texture texture, Color rarity)
    {
        Box(rect, Paper, Border);
        if (texture != null)
            GUI.DrawTexture(new Rect(rect.x + 6, rect.y + 6, rect.width - 12, rect.height - 12), texture, ScaleMode.ScaleToFit, true);
        else FishingUiTheme.DrawFlatRect(new Rect(rect.center.x - 5, rect.center.y - 5, 10, 10), Color.Lerp(rarity, Wood, .26f));
    }

    public static void Tag(Rect rect, string value, Color rarity)
    {
        Box(rect, Color.Lerp(Paper, rarity, .17f), Border);
        Text(new Rect(rect.x + 7, rect.y, rect.width - 14, rect.height), value, small, Ink);
    }

    public static void Name(Rect rect, string value) => Text(rect, value, heading, Ink);
    public static void Details(Rect rect, string value) => Text(rect, value, small, Caption);
    public static void Price(Rect rect, string value) => Text(rect, value, body, GoldInk);
    public static void Center(Rect rect, string value) => Text(rect, value, centered, Caption);

    public static void Footer(Rect panel, string message, float height)
    {
        float y = panel.yMax - height;
        FishingUiTheme.DrawFlatRect(new Rect(panel.x + 20, y, panel.width - 40, 1), Border);
        Center(new Rect(panel.x + 22, y + 2, panel.width - 44, height - 7), message);
    }

    public static bool Button(Rect rect, string value, bool primary = false, bool enabled = true)
    {
        bool interactive = GUI.enabled && enabled;
        Color fill = enabled ? (primary ? Olive : Cream) : Idle;
        if (interactive && rect.Contains(Event.current.mousePosition))
            fill = Color.Lerp(fill, Border, .22f);
        Box(rect, fill, Border);
        Text(rect, value, button, enabled ? Ink : Caption);
        bool previous = GUI.enabled;
        GUI.enabled = interactive;
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = previous;
        return clicked;
    }
}
