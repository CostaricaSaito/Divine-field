using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds a scrollable how-to-play page (headings, tables, cards, callouts) under a content root.</summary>
public static class HowToPlayPageBuilder
{
    const float HeadingSize = 44f;
    const float SubheadingSize = 36f;
    const float BodySize = 32f;
    const float CaptionSize = 24f;
    const float TableSize = 26f;
    const float MatrixTableSize = 24f;
    const float MatrixImageHeight = 156f;
    const float CardImageHeight = 220f;
    const float CardCaptionHeight = 48f;

    public const string ReactiveAttackKindMatrixName = "Table2_AttackKindMatrix";

    static Sprite _whiteSprite;

    public static void Build(RectTransform contentRoot, HowToPlayPage page, TMP_FontAsset font)
    {
        if (contentRoot == null || page == null) return;

        ClearChildren(contentRoot);
        EnsureVerticalLayout(contentRoot);

        if (page.Blocks == null) return;
        for (int i = 0; i < page.Blocks.Length; i++)
            AddBlock(contentRoot, page.Blocks[i], font);

        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);
    }

    static void AddBlock(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        if (block == null) return;
        switch (block.Kind)
        {
            case HowToPlayBlockKind.Heading:
                AddHeading(parent, block.Title, font, HeadingSize, Hex(0xFFD56A));
                break;
            case HowToPlayBlockKind.Subheading:
                AddHeading(parent, block.Title, font, SubheadingSize, Hex(0x7ED8FF));
                break;
            case HowToPlayBlockKind.Body:
                AddText(parent, block.Text, font, BodySize, Color.white, TextAlignmentOptions.TopLeft);
                break;
            case HowToPlayBlockKind.Callout:
                AddCallout(parent, block, font);
                break;
            case HowToPlayBlockKind.Table:
                AddTable(parent, block, font);
                break;
            case HowToPlayBlockKind.Cards:
                AddCards(parent, block, font);
                break;
            case HowToPlayBlockKind.Sprites:
                AddSprites(parent, block, font);
                break;
            case HowToPlayBlockKind.ElementGrid:
                AddElements(parent, block, font);
                break;
            case HowToPlayBlockKind.StatusList:
                AddStatusList(parent, block, font);
                break;
            case HowToPlayBlockKind.PopupSample:
                AddPopupSample(parent, block.Popup, font);
                break;
            case HowToPlayBlockKind.Divider:
                AddDivider(parent);
                break;
        }
    }

    static void AddHeading(RectTransform parent, string title, TMP_FontAsset font, float size, Color color)
    {
        if (string.IsNullOrEmpty(title)) return;
        AddText(parent, title, font, size, color, TextAlignmentOptions.TopLeft);
    }

    static void AddCallout(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        Color panel;
        Color titleColor;
        switch (block.CalloutStyle)
        {
            case HowToPlayCalloutStyle.Warn:
                panel = new Color(0.38f, 0.08f, 0.10f, 0.92f);
                titleColor = Hex(0xFF8A8A);
                break;
            case HowToPlayCalloutStyle.Gold:
                panel = new Color(0.28f, 0.20f, 0.05f, 0.92f);
                titleColor = Hex(0xFFD56A);
                break;
            default:
                panel = new Color(0.08f, 0.18f, 0.32f, 0.92f);
                titleColor = Hex(0x7ED8FF);
                break;
        }

        var root = CreatePanel(parent, "Callout", panel);
        var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 16, 16);
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        if (!string.IsNullOrEmpty(block.Title))
            AddText(root, block.Title, font, 30f, titleColor, TextAlignmentOptions.TopLeft);
        if (!string.IsNullOrEmpty(block.Text))
            AddText(root, block.Text, font, 28f, Color.white, TextAlignmentOptions.TopLeft);
    }

    /// <summary>Physical / magic attack columns × reflect / parry / nullify rows with example card art.</summary>
    public static RectTransform BuildReactiveAttackKindMatrix(RectTransform parent, TMP_FontAsset font)
    {
        if (parent == null) return null;

        var table = CreateStretch(ReactiveAttackKindMatrixName, parent);
        var tableLe = table.gameObject.GetComponent<LayoutElement>();
        tableLe.minHeight = 56f + 3f * (MatrixImageHeight + 52f);
        tableLe.flexibleWidth = 1f;

        var vlg = table.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        AddReactiveMatrixHeaderRow(table, font);
        for (int r = 0; r < HowToPlayReactiveMatrix.RowLabels.Length; r++)
        {
            var bg = (r % 2 == 0)
                ? new Color(0.10f, 0.10f, 0.16f, 0.88f)
                : new Color(0.14f, 0.14f, 0.22f, 0.88f);
            AddReactiveMatrixDataRow(table, font, HowToPlayReactiveMatrix.RowLabels[r], HowToPlayReactiveMatrix.ExampleCards[r], bg);
        }

        return table;
    }

    static void AddReactiveMatrixHeaderRow(RectTransform table, TMP_FontAsset font)
    {
        var row = CreatePanel(table, "Header", new Color(0.18f, 0.12f, 0.36f, 0.96f));
        ConfigureMatrixRow(row, 56f);
        AddReactiveMatrixTextCell(row, font, string.Empty, Hex(0xFFD56A), true, 0.6f);
        AddReactiveMatrixTextCell(row, font, "物理", Hex(0xFFD56A), true, 1.4f);
        AddReactiveMatrixTextCell(row, font, "魔法", Hex(0xFFD56A), true, 1.4f);
    }

    static void AddReactiveMatrixDataRow(
        RectTransform table,
        TMP_FontAsset font,
        string rowLabel,
        string[] cardPaths,
        Color bg)
    {
        var row = CreatePanel(table, "Row", bg);
        ConfigureMatrixRow(row, MatrixImageHeight + 36f);
        AddReactiveMatrixTextCell(row, font, rowLabel, Color.white, false, 0.9f);
        for (int c = 0; c < 2; c++)
        {
            string path = (cardPaths != null && c < cardPaths.Length) ? cardPaths[c] : null;
            AddReactiveMatrixImageCell(row, path);
        }
    }

    static void ConfigureMatrixRow(RectTransform row, float minHeight)
    {
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(10, 10, 10, 10);
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var rowLe = row.gameObject.GetComponent<LayoutElement>();
        if (rowLe == null)
            rowLe = row.gameObject.AddComponent<LayoutElement>();
        rowLe.minHeight = minHeight;
        rowLe.flexibleWidth = 1f;
    }

    static void AddReactiveMatrixTextCell(
        RectTransform row,
        TMP_FontAsset font,
        string text,
        Color color,
        bool header,
        float flexibleWidth)
    {
        float size = header ? MatrixTableSize : MatrixTableSize - 1f;
        var align = header ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        var tmp = CreateTmp(row, "Cell", text ?? string.Empty, font, size, color, align);
        var le = tmp.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = flexibleWidth;
        le.minWidth = 80f;
        if (header)
            le.minHeight = 36f;
    }

    static void AddReactiveMatrixImageCell(RectTransform row, string cardResourcePath)
    {
        var cell = CreateStretch("CardCell", row);
        var vlg = cell.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        var le = cell.gameObject.GetComponent<LayoutElement>();
        le.flexibleWidth = 1.4f;
        le.minWidth = 80f;
        le.minHeight = MatrixImageHeight;

        var sprite = HowToPlayArt.Card(cardResourcePath);
        if (sprite != null)
            AddImage(cell, sprite, MatrixImageHeight);
    }

    static void AddTable(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        if (block.Headers == null || block.Headers.Length == 0) return;

        int cols = block.Headers.Length;
        var table = CreateStretch("Table", parent);
        var vlg = table.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        AddTableRow(table, block.Headers, font, Hex(0xFFD56A), new Color(0.18f, 0.12f, 0.36f, 0.96f), true, cols);

        if (block.Rows == null) return;
        for (int r = 0; r < block.Rows.Length; r++)
        {
            var bg = (r % 2 == 0)
                ? new Color(0.10f, 0.10f, 0.16f, 0.88f)
                : new Color(0.14f, 0.14f, 0.22f, 0.88f);
            AddTableRow(table, block.Rows[r], font, Color.white, bg, false, cols);
        }
    }

    static void AddTableRow(
        RectTransform table,
        string[] cells,
        TMP_FontAsset font,
        Color textColor,
        Color bg,
        bool header,
        int cols)
    {
        var row = CreatePanel(table, header ? "Header" : "Row", bg);
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(10, 10, 10, 10);
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        var rowLe = row.gameObject.GetComponent<LayoutElement>();
        if (rowLe == null)
            rowLe = row.gameObject.AddComponent<LayoutElement>();
        rowLe.minHeight = header ? 56f : 108f;
        rowLe.flexibleWidth = 1f;

        for (int c = 0; c < cols; c++)
        {
            string cell = (cells != null && c < cells.Length) ? cells[c] : string.Empty;
            var tmp = CreateTmp(row, $"Cell{c}", cell, font, header ? TableSize : TableSize - 1f, textColor, TextAlignmentOptions.MidlineLeft);
            var le = tmp.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = c == 0 ? 0.9f : 1.4f;
            le.minWidth = 80f;
        }
    }

    static void AddCards(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        if (block.CardPaths == null || block.CardPaths.Length == 0) return;

        var grid = CreateStretch("Cards", parent);
        var glg = grid.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(176f, CardImageHeight + CardCaptionHeight);
        glg.spacing = new Vector2(16f, 16f);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 4;
        glg.childAlignment = TextAnchor.UpperCenter;
        glg.padding = new RectOffset(0, 0, 8, 8);

        int count = 0;
        for (int i = 0; i < block.CardPaths.Length; i++)
        {
            var card = HowToPlayArt.LoadCard(block.CardPaths[i]);
            if (card == null || card.cardImage == null) continue;
            AddLabeledImage(grid, card.cardImage, card.cardName, font, CardImageHeight);
            count++;
        }

        int rows = Mathf.Max(1, Mathf.CeilToInt(count / 4f));
        var le = grid.gameObject.AddComponent<LayoutElement>();
        le.minHeight = rows * (CardImageHeight + CardCaptionHeight + 16f) + 16f;
        le.preferredHeight = le.minHeight;
        le.flexibleWidth = 1f;
    }

    static void AddSprites(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        var grid = CreateStretch("Sprites", parent);
        var glg = grid.gameObject.AddComponent<GridLayoutGroup>();
        float imgH = block.ImageHeight > 0f ? block.ImageHeight : 160f;
        glg.cellSize = new Vector2(200f, imgH + 44f);
        glg.spacing = new Vector2(14f, 14f);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 4;
        glg.childAlignment = TextAnchor.UpperCenter;

        int count = 0;
        if (block.SummonPaths != null)
        {
            for (int i = 0; i < block.SummonPaths.Length; i++)
            {
                var summon = HowToPlayArt.LoadSummon(block.SummonPaths[i]);
                if (summon == null) continue;
                var sprite = summon.GetBattleStatusIconSprite();
                if (sprite == null) continue;
                AddLabeledImage(grid, sprite, summon.summonName, font, imgH);
                count++;
            }
        }

        if (block.SpritePaths != null)
        {
            for (int i = 0; i < block.SpritePaths.Length; i++)
            {
                var sprite = HowToPlayArt.Ui(block.SpritePaths[i]);
                if (sprite == null) continue;
                string caption = (block.SpriteCaptions != null && i < block.SpriteCaptions.Length)
                    ? block.SpriteCaptions[i]
                    : string.Empty;
                AddLabeledImage(grid, sprite, caption, font, imgH);
                count++;
            }
        }

        int cols = 4;
        int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)cols));
        var le = grid.gameObject.AddComponent<LayoutElement>();
        le.minHeight = rows * (imgH + 44f + 14f) + 8f;
        le.preferredHeight = le.minHeight;
        le.flexibleWidth = 1f;
    }

    static void AddElements(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        if (block.Elements == null || block.Elements.Length == 0) return;

        var grid = CreateStretch("Elements", parent);
        var glg = grid.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(190f, 150f);
        glg.spacing = new Vector2(12f, 12f);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 4;
        glg.childAlignment = TextAnchor.UpperCenter;

        for (int i = 0; i < block.Elements.Length; i++)
        {
            var element = block.Elements[i];
            var cell = CreatePanel(grid, element.ToString(), new Color(0.08f, 0.08f, 0.12f, 0.85f));
            var vlg = cell.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 10, 10);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var sprite = HowToPlayArt.Element(element);
            if (sprite != null)
                AddImage(cell, sprite, 72f);

            string label = ElementLabel(element);
            AddText(cell, label, font, 26f, ElementHelper.GetElementColor(element), TextAlignmentOptions.Center);
        }

        int rows = Mathf.Max(1, Mathf.CeilToInt(block.Elements.Length / 4f));
        var le = grid.gameObject.AddComponent<LayoutElement>();
        le.minHeight = rows * 162f;
        le.preferredHeight = le.minHeight;
        le.flexibleWidth = 1f;
    }

    static void AddStatusList(RectTransform parent, HowToPlayBlock block, TMP_FontAsset font)
    {
        if (block.StatusRows == null) return;

        var list = CreateStretch("StatusList", parent);
        var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        for (int i = 0; i < block.StatusRows.Length; i++)
        {
            var rowData = block.StatusRows[i];
            if (rowData == null) continue;

            StatusEffectPresentation.GetPopupColors(rowData.Type, out var panelBg, out var nameColor);
            panelBg.a = 0.88f;

            var row = CreatePanel(list, rowData.Type.ToString(), panelBg);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 16, 10, 10);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            var icon = HowToPlayArt.Status(rowData.Type);
            if (icon != null)
            {
                var img = AddImage(row, icon, 72f);
                var imgLe = img.gameObject.GetComponent<LayoutElement>();
                imgLe.flexibleWidth = 0f;
                imgLe.preferredWidth = 72f;
                imgLe.minWidth = 72f;
            }

            var textCol = CreateStretch("Text", row);
            var textVlg = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
            textVlg.spacing = 4f;
            textVlg.childAlignment = TextAnchor.UpperLeft;
            textVlg.childControlWidth = true;
            textVlg.childControlHeight = true;
            textVlg.childForceExpandWidth = true;
            textVlg.childForceExpandHeight = false;

            string name = StatusEffectPresentation.GetDisplayName(rowData.Type);
            AddText(textCol, name, font, 30f, nameColor, TextAlignmentOptions.TopLeft);
            AddText(textCol, rowData.Description, font, 26f, Color.white, TextAlignmentOptions.TopLeft);

            var rowLe = row.gameObject.GetComponent<LayoutElement>();
            if (rowLe == null)
                rowLe = row.gameObject.AddComponent<LayoutElement>();
            rowLe.minHeight = 92f;
            rowLe.flexibleWidth = 1f;
        }
    }

    static void AddPopupSample(RectTransform parent, HowToPlayPopupSample sample, TMP_FontAsset font)
    {
        if (sample == null) return;

        var root = CreatePanel(parent, "PopupSample", sample.PanelColor);
        var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 22, 22);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var le = root.gameObject.GetComponent<LayoutElement>();
        if (le == null)
            le = root.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 170f;
        le.preferredHeight = 190f;

        if (!string.IsNullOrEmpty(sample.Title))
            AddText(root, sample.Title, font, 48f, sample.TitleColor, TextAlignmentOptions.Center);
        if (!string.IsNullOrEmpty(sample.English))
            AddText(root, sample.English, font, 22f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        if (!string.IsNullOrEmpty(sample.Caption))
            AddText(root, sample.Caption, font, 28f, Color.white, TextAlignmentOptions.Center);
        if (!string.IsNullOrEmpty(sample.Hint))
            AddText(root, sample.Hint, font, 24f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
    }

    static void AddDivider(RectTransform parent)
    {
        var line = CreatePanel(parent, "Divider", new Color(1f, 1f, 1f, 0.22f));
        var le = line.gameObject.GetComponent<LayoutElement>();
        if (le == null)
            le = line.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 2f;
        le.preferredHeight = 2f;
        le.flexibleWidth = 1f;
    }

    static void AddLabeledImage(RectTransform parent, Sprite sprite, string caption, TMP_FontAsset font, float imageHeight)
    {
        var cell = CreateStretch("Item", parent);
        var vlg = cell.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 4f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        AddImage(cell, sprite, imageHeight);
        AddText(cell, caption ?? string.Empty, font, CaptionSize, Color.white, TextAlignmentOptions.Center);
    }

    static Image AddImage(RectTransform parent, Sprite sprite, float height)
    {
        var go = new GameObject("Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.color = Color.white;
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleWidth = 1f;
        return img;
    }

    static TextMeshProUGUI AddText(
        RectTransform parent,
        string text,
        TMP_FontAsset font,
        float size,
        Color color,
        TextAlignmentOptions align)
    {
        var tmp = CreateTmp(parent, "Text", text, font, size, color, align);
        var le = tmp.gameObject.AddComponent<LayoutElement>();
        float minH = size + 12f;
        float prefH = tmp.GetPreferredValues(text ?? string.Empty, 820f, 0f).y;
        le.minHeight = minH;
        le.preferredHeight = Mathf.Max(minH, prefH);
        le.flexibleWidth = 1f;
        return tmp;
    }

    static TextMeshProUGUI CreateTmp(
        RectTransform parent,
        string name,
        string text,
        TMP_FontAsset font,
        float size,
        Color color,
        TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableWordWrapping = true;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.text = text ?? string.Empty;
        return tmp;
    }

    static RectTransform CreatePanel(RectTransform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = color;
        img.raycastTarget = false;
        img.type = Image.Type.Sliced;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        var le = go.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        return rt;
    }

    static RectTransform CreateStretch(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        var le = go.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        return rt;
    }

    static void EnsureVerticalLayout(RectTransform contentRoot)
    {
        var vlg = contentRoot.GetComponent<VerticalLayoutGroup>();
        if (vlg == null)
            vlg = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.spacing = 18f;
        vlg.padding = new RectOffset(12, 28, 12, 40);

        var fitter = contentRoot.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = contentRoot.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    static void ClearChildren(RectTransform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
            Object.Destroy(root.GetChild(i).gameObject);
    }

    static Sprite WhiteSprite()
    {
        if (_whiteSprite != null) return _whiteSprite;
        var tex = Texture2D.whiteTexture;
        _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 4f);
        _whiteSprite.name = "HowToPlayWhite";
        return _whiteSprite;
    }

    static Color Hex(int rgb)
    {
        return new Color32(
            (byte)((rgb >> 16) & 0xFF),
            (byte)((rgb >> 8) & 0xFF),
            (byte)(rgb & 0xFF),
            255);
    }

    static string ElementLabel(ElementType element)
    {
        switch (element)
        {
            case ElementType.Fire: return "炎";
            case ElementType.Water: return "水";
            case ElementType.Wind: return "風";
            case ElementType.Thunder: return "雷";
            case ElementType.Steel: return "鋼";
            case ElementType.Ice: return "氷";
            case ElementType.Dark: return "闇";
            case ElementType.Light: return "光";
            default: return "無";
        }
    }
}
