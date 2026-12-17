using System;
using System.IO;
using BilingualKeyboard;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class VirtualKeyboardBuilder
{
    private const string Folder = "Assets/VirtualKeyboard/";
    private const string PackageFolder = "Packages/com.gamefab-cn.virtual-keyboard/";
    public const string PrefabPath = Folder + "VirtualKeyboard.prefab";
    public const string ScenePath = Folder + "VirtualKeyboardDemo.unity";
    private static Sprite rounded;
    private static TMP_FontAsset latin;

    [MenuItem("Tools/Virtual Keyboard/Create Prefab and Demo", true)]
    private static bool CanBuildFromMenu()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) return false;
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Tools/Virtual Keyboard/Create Prefab and Demo")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
            AssetDatabase.CreateFolder("Assets", "VirtualKeyboard");
        rounded = CreateRoundedSprite();
        latin = CreateDisplayFont();
        RectTransform root = Rect("VirtualKeyboard", null);
        root.anchorMin = root.pivot = new Vector2(0.5f, 0);
        root.anchorMax = new Vector2(0.5f, 0);
        root.sizeDelta = new Vector2(390, 348);
        root.anchoredPosition = Vector2.zero;
        Graphic(root, KeyboardPalette.Surface, false);
        var keyboard = root.gameObject.AddComponent<VirtualKeyboard>();

        var tabs = new Button[4];
        string[] tabLabels = { "全键盘", "九宫格", "数字", "中 / EN" };
        string[] tabCommands = { "qwerty", "nine", "numbers", "language" };
        float[] widths = { 81, 81, 68, 120 };
        float left = 12;
        RectTransform tabRow = Rect("ModeTabs", root, 0, 11, 390, 34);
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i] = ButtonAt(tabRow, tabLabels[i], left, 0, widths[i], 34, 13, KeyboardPalette.Soft);
            UnityEventTools.AddStringPersistentListener(tabs[i].onClick, keyboard.PressModeTab, tabCommands[i]);
            left += widths[i] + 5;
        }
        tabs[0].image.color = KeyboardPalette.Accent;
        tabs[0].GetComponentInChildren<TMP_Text>().color = Color.white;

        RectTransform candidates = Rect("CandidateBar", root, 10, 52, 370, 47);
        Graphic(candidates, KeyboardPalette.Soft, false);
        Button compositionButton = ButtonAt(candidates, "拼音输入", 5, 7, 73, 33, 12, KeyboardPalette.Soft);
        TMP_Text composition = compositionButton.GetComponentInChildren<TMP_Text>();
        composition.color = KeyboardPalette.Muted;
        UnityEventTools.AddStringPersistentListener(compositionButton.onClick, keyboard.Press, "candidatePage");
        var candidateLabels = new TMP_Text[4];
        for (int i = 0; i < candidateLabels.Length; i++)
        {
            var button = ButtonAt(candidates, "Candidate" + i, 81 + i * 71, 7, 67, 33, 15,
                i == 0 ? KeyboardPalette.Mint : KeyboardPalette.Soft);
            candidateLabels[i] = button.GetComponentInChildren<TMP_Text>();
            UnityEventTools.AddStringPersistentListener(button.onClick, keyboard.Press, "pick:" + i);
            button.gameObject.SetActive(false);
        }

        var layouts = new GameObject[6];
        for (int i = 0; i < layouts.Length; i++)
        {
            string[] names = { "ChineseQwerty", "ChineseNine", "EnglishQwerty", "EnglishNine", "Numbers", "Symbols" };
            RectTransform panel = Rect(names[i], root, 0, 109, 390, 199);
            layouts[i] = panel.gameObject;
            if (i < 4 && i % 2 == 0) Qwerty(panel, keyboard, i == 0);
            else if (i < 5) Nine(panel, keyboard, i == 1, i == 4);
            else Symbols(panel, keyboard);
            panel.gameObject.SetActive(i == 0);
        }

        Graphic(Rect("HomeIndicator", root, 134, 329, 122, 5), KeyboardPalette.Ink, false);
        var serialized = new SerializedObject(keyboard);
        serialized.FindProperty("lexicon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(FindPackageAssetPath("KeyboardLexicon.txt"));
        if (latin != TMP_Settings.defaultFontAsset) serialized.FindProperty("bundledFont").objectReferenceValue = latin;
        serialized.FindProperty("compositionLabel").objectReferenceValue = composition;
        SetArray(serialized, "candidateLabels", candidateLabels);
        SetArray(serialized, "layouts", layouts);
        SetArray(serialized, "tabs", tabs);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root.gameObject);
        BuildDemo();
        AssetDatabase.SaveAssets();
    }

    private static void SetArray(SerializedObject obj, string name, UnityEngine.Object[] values)
    {
        var array = obj.FindProperty(name);
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void Qwerty(RectTransform panel, VirtualKeyboard keyboard, bool chinese)
    {
        string[] letters = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        for (int i = 0; i < letters.Length; i++)
        {
            RectTransform row = Row(panel, i);
            float x = i == 0 ? 10 : i == 1 ? 28.75f : 64;
            if (i == 2) Key(row, keyboard, chinese ? "分词" : "⇧", chinese ? "split" : "shift", 12, 47, 1);
            foreach (char letter in letters[i])
            {
                Key(row, keyboard, char.ToUpperInvariant(letter).ToString(), letter.ToString(), x, 32.5f);
                x += 37.5f;
            }
            if (i == 2) Key(row, keyboard, "⌫", "delete", 330, 47, 1);
        }
        LettersFooter(panel, keyboard, chinese);
    }

    private static void Nine(RectTransform panel, VirtualKeyboard keyboard, bool chinese, bool numeric)
    {
        string[] groups = { "标点", "ABC", "DEF", "GHI", "JKL", "MNO", "PQRS", "TUV", "WXYZ" };
        string[] special = numeric ? new[] { "⌫", "−", "+" } : new[] { "⌫", chinese ? "分词" : "⇧", chinese ? "。" : "." };
        string[] commands = numeric ? new[] { "delete", "text:-", "text:+" } : new[] { "delete", chinese ? "split" : "shift", chinese ? "text:。" : "text:." };
        for (int y = 0; y < 3; y++)
        {
            RectTransform row = Row(panel, y);
            for (int x = 0; x < 3; x++)
            {
                int index = y * 3 + x;
                string digit = (index + 1).ToString();
                string command = numeric ? "text:" + digit : index == 0 ? "symbols" : "t9:" + digit;
                Key(row, keyboard, digit, command, 9 + x * 91, 86, 0, numeric ? null : index == 0 && !chinese ? "Punct." : groups[index]);
            }
            Key(row, keyboard, special[y], commands[y], 282, 99, 1);
        }
        if (!numeric) { LettersFooter(panel, keyboard, chinese); return; }
        RectTransform footer = Row(panel, 3);
        Key(footer, keyboard, "返回", "back", 9, 86, 1);
        Key(footer, keyboard, "0", "text:0", 100, 86);
        Key(footer, keyboard, ".", "text:.", 191, 86);
        Key(footer, keyboard, "完成", "done", 282, 99, 2);
    }

    private static void Symbols(RectTransform panel, VirtualKeyboard keyboard)
    {
        string[] rows = { "！？，。、；：…", "（）「」《》—·", "@#&%¥/*⌫" };
        for (int i = 0; i < rows.Length; i++)
        {
            RectTransform row = Row(panel, i);
            for (int k = 0; k < rows[i].Length; k++)
            {
                string label = rows[i][k].ToString();
                Key(row, keyboard, label, label == "⌫" ? "delete" : "text:" + label, 9 + k * 47, 42, label == "⌫" ? 1 : 0);
            }
        }
        RectTransform footer = Row(panel, 3);
        Key(footer, keyboard, "123", "numbers", 9, 69, 1);
        Key(footer, keyboard, "空格", "space", 83, 213);
        Key(footer, keyboard, "完成", "done", 301, 80, 2);
    }

    private static void LettersFooter(RectTransform panel, VirtualKeyboard keyboard, bool chinese)
    {
        RectTransform row = Row(panel, 3);
        Key(row, keyboard, "123", "numbers", 12, 59, 1);
        Key(row, keyboard, chinese ? "，" : ",", chinese ? "text:，" : "text:,", 76, 35);
        Key(row, keyboard, chinese ? "空格" : "space", "space", 116, 151);
        Key(row, keyboard, chinese ? "。" : ".", chinese ? "text:。" : "text:.", 272, 34);
        Key(row, keyboard, chinese ? "换行" : "return", "enter", 311, 67, 2);
    }

    private static RectTransform Row(RectTransform panel, int index) => Rect("Row" + (index + 1), panel, 0, index * 51, 390, 46);

    private static void Key(RectTransform row, VirtualKeyboard keyboard, string label, string command,
        float x, float width, int role = 0, string sub = null)
    {
        if (command == "delete" && !latin.HasCharacter('⌫', false, true)) label = "退格";
        if (command == "shift" && !latin.HasCharacter('⇧', false, true)) label = "Shift";
        Color color = role == 0 ? Color.white : role == 1 ? (Color)KeyboardPalette.Mint : KeyboardPalette.Accent;
        var button = ButtonAt(row, label, x, 0, width, 46, label.Length == 1 ? 19 : 13, color);
        TMP_Text main = button.GetComponentInChildren<TMP_Text>();
        main.color = role == 2 ? Color.white : KeyboardPalette.Ink;
        main.fontStyle = FontStyles.Bold;
        if (!string.IsNullOrEmpty(sub))
        {
            main.rectTransform.offsetMin = new Vector2(0, 16);
            main.rectTransform.offsetMax = new Vector2(0, -2);
            Label(Rect("LetterGroup", (RectTransform)button.transform, 0, 26, width, 16), sub, 10, KeyboardPalette.Muted);
        }
        UnityEventTools.AddStringPersistentListener(button.onClick, keyboard.Press, command);
    }

    private static Button ButtonAt(RectTransform parent, string title, float x, float y, float w, float h, int size, Color color)
    {
        RectTransform rect = Rect(title, parent, x, y, w, h);
        Image image = Graphic(rect, color, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock states = button.colors;
        states.pressedColor = new Color(0.75f, 0.83f, 0.77f);
        states.highlightedColor = new Color(0.92f, 0.96f, 0.92f);
        states.disabledColor = new Color(1, 1, 1, 0.55f);
        states.fadeDuration = 0.08f;
        button.colors = states;
        RectTransform label = Rect("Label", rect);
        Stretch(label, Vector2.zero, Vector2.zero);
        Label(label, title, size, KeyboardPalette.Ink);
        return button;
    }

    private static RectTransform Rect(string name, Transform parent, float x = 0, float y = 0, float w = 0, float h = 0)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private static Image Graphic(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = rounded;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static TMP_Text Label(RectTransform rect, string value, int size, Color color)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = latin;
        label.fontSize = size;
        label.fontSizeMin = 10;
        label.fontSizeMax = size;
        label.enableAutoSizing = true;
        label.enableWordWrapping = false;
        label.richText = false;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.raycastTarget = false;
        label.text = value;
        return label;
    }

    private static Sprite CreateRoundedSprite()
    {
        const int size = 32;
        const float radius = 10;
        const string path = Folder + "RoundedPanel.png";
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var delta = new Vector2(Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), 0),
                    Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius), 0));
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius + 0.5f - delta.magnitude)));
            }
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = Vector4.one * radius;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static TMP_FontAsset CreateDisplayFont()
    {
        string path = FindPackageAssetPath("NotoSansCJK-Regular SDF.asset");
        var saved = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (saved != null) return saved;
        var source = AssetDatabase.LoadAssetAtPath<Font>(FindPackageAssetPath("NotoSansCJKsc-Regular.otf"));
        if (source == null) return TMP_Settings.defaultFontAsset;
        var asset = TMP_FontAsset.CreateFontAsset(source, 48, 6,
            UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        AssetDatabase.CreateAsset(asset, path);
        asset.material.name = "Noto Sans CJK SDF Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        asset.atlasTexture.name = "Noto Sans CJK Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
        asset.TryAddCharacters("全键盘九宫格数字中符号返回数字输入常用标点与特殊字符空格完成换行分词拼音你好新建便笺记录一些新的点子今天的想法预览⌫⇧");
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static string FindPackageAssetPath(string assetName)
    {
        string packagePath = PackageFolder + assetName;
        return AssetDatabase.LoadMainAssetAtPath(packagePath) != null ? packagePath : Folder + assetName;
    }

    private static void BuildDemo()
    {
        Scene previous = SceneManager.GetActiveScene();
        bool additive = !Application.isBatchMode;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
            additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390, 700);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        RectTransform backdrop = Rect("Backdrop", canvas.transform);
        Stretch(backdrop, Vector2.zero, Vector2.zero);
        Graphic(backdrop, KeyboardPalette.Paper, false);
        RectTransform phone = Rect("InputPreview", canvas.transform, 0, 0, 390, 700);
        phone.anchorMin = phone.anchorMax = phone.pivot = new Vector2(0.5f, 0.5f);
        phone.anchoredPosition = Vector2.zero;
        var eyebrow = Label(Rect("PreviewLabel", phone, 24, 51, 180, 21), "输入预览", 13, KeyboardPalette.Muted);
        eyebrow.alignment = TextAlignmentOptions.Left;
        var heading = Label(Rect("Title", phone, 22, 76, 300, 49), "新建便笺", 31, KeyboardPalette.Ink);
        heading.alignment = TextAlignmentOptions.Left;
        heading.fontStyle = FontStyles.Bold;

        RectTransform card = Rect("NoteCard", phone, 20, 137, 350, 173);
        Graphic(card, new Color32(214, 223, 212, 255), false);
        RectTransform inner = Rect("Paper", card);
        Stretch(inner, Vector2.one, -Vector2.one);
        Graphic(inner, Color.white, false);
        var caption = Label(Rect("NoteLabel", card, 18, 14, 250, 22), "今天的想法", 14, KeyboardPalette.Muted);
        caption.alignment = TextAlignmentOptions.Left;

        GameObject field = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        field.name = "NoteInput";
        var fieldRect = (RectTransform)field.transform;
        fieldRect.SetParent(card, false);
        fieldRect.anchorMin = fieldRect.anchorMax = fieldRect.pivot = Vector2.up;
        fieldRect.sizeDelta = new Vector2(330, 121);
        fieldRect.anchoredPosition = new Vector2(10, -42);
        field.GetComponent<Image>().color = Color.clear;
        var input = field.GetComponent<TMP_InputField>();
        input.lineType = TMP_InputField.LineType.MultiLineNewline;
        input.shouldHideSoftKeyboard = true;
        input.richText = false;
        input.textComponent.fontSize = 22;
        input.textComponent.color = KeyboardPalette.Ink;
        var placeholder = (TMP_Text)input.placeholder;
        placeholder.fontSize = 19;
        placeholder.color = KeyboardPalette.Muted;
        placeholder.text = "记录一些新的点子";

        var keyboard = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), phone)).GetComponent<VirtualKeyboard>();
        var serialized = new SerializedObject(keyboard);
        serialized.FindProperty("target").objectReferenceValue = input;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(keyboard);
        var demo = phone.gameObject.AddComponent<KeyboardDemo>();
        serialized = new SerializedObject(demo);
        serialized.FindProperty("keyboard").objectReferenceValue = keyboard;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, ScenePath);
        if (additive)
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
