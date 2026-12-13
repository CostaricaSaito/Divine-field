using UnityEngine;

public enum HowToPlayBlockKind
{
    Heading = 0,
    Subheading = 1,
    Body = 2,
    Callout = 3,
    Table = 4,
    Cards = 5,
    Sprites = 6,
    ElementGrid = 7,
    StatusList = 8,
    PopupSample = 9,
    Divider = 10,
}

public enum HowToPlayCalloutStyle
{
    Tip = 0,
    Warn = 1,
    Gold = 2,
}

public sealed class HowToPlayPopupSample
{
    public string Title;
    public string English;
    public string Caption;
    public string Hint;
    public Color PanelColor;
    public Color TitleColor;
}

public sealed class HowToPlayStatusRow
{
    public StatusEffectType Type;
    public string Description;
}

public sealed class HowToPlayBlock
{
    public HowToPlayBlockKind Kind;
    public string Title;
    public string Text;
    public HowToPlayCalloutStyle CalloutStyle;
    public string[] Headers;
    public string[][] Rows;
    public string[] CardPaths;
    public string[] SpritePaths;
    public string[] SpriteCaptions;
    public float ImageHeight = 160f;
    public ElementType[] Elements;
    public HowToPlayStatusRow[] StatusRows;
    public HowToPlayPopupSample Popup;
    public string[] SummonPaths;
}

public sealed class HowToPlayPage
{
    public string Title;
    public HowToPlayBlock[] Blocks;
}

public static class HowToPlayBlocks
{
    public static HowToPlayBlock Heading(string title)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Heading, Title = title };
    }

    public static HowToPlayBlock Subheading(string title)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Subheading, Title = title };
    }

    public static HowToPlayBlock Body(string text)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Body, Text = text };
    }

    public static HowToPlayBlock Tip(string title, string text)
    {
        return new HowToPlayBlock
        {
            Kind = HowToPlayBlockKind.Callout,
            CalloutStyle = HowToPlayCalloutStyle.Tip,
            Title = title,
            Text = text,
        };
    }

    public static HowToPlayBlock Warn(string title, string text)
    {
        return new HowToPlayBlock
        {
            Kind = HowToPlayBlockKind.Callout,
            CalloutStyle = HowToPlayCalloutStyle.Warn,
            Title = title,
            Text = text,
        };
    }

    public static HowToPlayBlock Gold(string title, string text)
    {
        return new HowToPlayBlock
        {
            Kind = HowToPlayBlockKind.Callout,
            CalloutStyle = HowToPlayCalloutStyle.Gold,
            Title = title,
            Text = text,
        };
    }

    public static HowToPlayBlock Table(string[] headers, params string[][] rows)
    {
        return new HowToPlayBlock
        {
            Kind = HowToPlayBlockKind.Table,
            Headers = headers,
            Rows = rows,
        };
    }

    public static HowToPlayBlock Cards(params string[] cardPaths)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Cards, CardPaths = cardPaths };
    }

    public static HowToPlayBlock Sprites(float height, string[] paths, string[] captions)
    {
        return new HowToPlayBlock
        {
            Kind = HowToPlayBlockKind.Sprites,
            SpritePaths = paths,
            SpriteCaptions = captions,
            ImageHeight = height,
        };
    }

    public static HowToPlayBlock Elements(params ElementType[] elements)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.ElementGrid, Elements = elements };
    }

    public static HowToPlayBlock StatusList(params HowToPlayStatusRow[] rows)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.StatusList, StatusRows = rows };
    }

    public static HowToPlayStatusRow Status(StatusEffectType type, string description)
    {
        return new HowToPlayStatusRow { Type = type, Description = description };
    }

    public static HowToPlayBlock Popup(HowToPlayPopupSample sample)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.PopupSample, Popup = sample };
    }

    public static HowToPlayBlock Divider()
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Divider };
    }

    public static HowToPlayBlock Summons(params string[] summonPaths)
    {
        return new HowToPlayBlock { Kind = HowToPlayBlockKind.Sprites, SummonPaths = summonPaths, ImageHeight = 180f };
    }
}

public static class HowToPlayRichText
{
    public const string Hp = "<color=#FF6B6B><b>HP</b></color>";
    public const string Mp = "<color=#6EC8FF><b>MP</b></color>";
    public const string Gp = "<color=#FFD24A><b>GP</b></color>";

    public static string Gold(string text) => $"<color=#FFD56A><b>{text}</b></color>";
    public static string Red(string text) => $"<color=#FF8A8A><b>{text}</b></color>";
    public static string Cyan(string text) => $"<color=#7ED8FF><b>{text}</b></color>";
    public static string Violet(string text) => $"<color=#C9A0FF><b>{text}</b></color>";
    public static string Orange(string text) => $"<color=#FFB060><b>{text}</b></color>";
}
