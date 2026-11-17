using BaseLib.Config;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.addons.mega_text;
using PenanceMod.Scripts.Cards;
using PenanceMod.Scripts.Utils;

public partial class ChallengeSelectorUI : Control
{
    private static readonly (int Id, int TextNumber, string Portrait)[] Decks =
    [
        (0, 0, nameof(Censure)),
        .. PenanceChallenges.Presets
    ];

    private readonly Dictionary<int, CheckBox> _options = [];
    private MegaLabel _deckTitle = null!;
    private MegaRichTextLabel _deckDescription = null!;
    private TextureRect _deckPortrait = null!;
    private TextureRect.StretchModeEnum _portraitStretchMode;

    public void Initialize(Texture2D? leftArrow, Texture2D? rightArrow, Control? challengeSelector)
    {
        // Render a native card without changing the canonical card model or adding it to the deck.
        var preview = NCard.Create(ModelDb.Card<CourtRehearsal>());
        if (preview == null)
            return;

        GetNode<Node2D>("SubViewportContainer/SubViewport/PresetPreviewAnchor").AddChild(preview);
        preview.Position = Vector2.Zero;
        preview.UpdateVisuals(PileType.None, CardPreviewMode.None);
        preview.GetNode<CanvasItem>("%EnergyIcon").Hide();
        _deckTitle = preview.GetNode<MegaLabel>("%TitleLabel");
        _deckDescription = preview.GetNode<MegaRichTextLabel>("%DescriptionLabel");
        _deckPortrait = preview.GetNode<TextureRect>("%Portrait");
        _portraitStretchMode = _deckPortrait.StretchMode;
        GetNode<Label>("Heading").Text = CharacterText("DECK_SELECTOR");

        var previous = GetNode<TextureButton>("ArrowContainer/LeftArrow");
        previous.TextureNormal = leftArrow;
        previous.TooltipText = CharacterText("DECK_PREVIOUS");
        previous.Pressed += () => ChangeDeck(-1);

        var next = GetNode<TextureButton>("ArrowContainer/RightArrow");
        next.TextureNormal = rightArrow;
        next.TooltipText = CharacterText("DECK_NEXT");
        next.Pressed += () => ChangeDeck(1);

        if (challengeSelector != null)
            InitializeChallengeMenu(challengeSelector);

        RefreshSelection();
    }

    private void InitializeChallengeMenu(Control challengeSelector)
    {
        var menu = challengeSelector.GetNode<PanelContainer>("ChallengeMenuPanel");
        var toggle = challengeSelector.GetNode<Button>("ToggleMenuButton");
        toggle.Text = CharacterText("CHALLENGE_TOGGLE_BTN");
        toggle.Pressed += () => menu.Visible = !menu.Visible;
        menu.GetNode<Label>("VBoxContainer/ChallengeLabel").Text = CharacterText("CHALLENGE_TITLE");
        CreateChallengeOptions(menu.GetNode<VBoxContainer>("VBoxContainer/ScrollContainer/OptionsVBox"));
    }

    private void CreateChallengeOptions(VBoxContainer options)
    {
        foreach (var (id, textNumber) in PenanceChallenges.Options)
            AddChallengeCheckbox(options, id, PenanceChallenges.OptionDescriptionKey(textNumber));
        foreach (var (id, textNumber, _) in PenanceChallenges.Presets)
            AddChallengeCheckbox(options, id, PenanceChallenges.PresetDescriptionKey(textNumber));
    }

    private void AddChallengeCheckbox(VBoxContainer options, int id, string descriptionKey)
    {
        var checkbox = new CheckBox
        {
            Text = new LocString("relics", descriptionKey).GetFormattedText(),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        checkbox.AddThemeFontSizeOverride("font_size", 24);
        options.AddChild(checkbox);
        _options.Add(id, checkbox);
        checkbox.Toggled += enabled =>
        {
            var challenges = PenanceConfig.EnabledChallengeIds;
            if (enabled)
                challenges.Add(id);
            else
                challenges.Remove(id);
            SaveAndRefreshSelection();
        };
    }

    private void ChangeDeck(int direction)
    {
        int[] selected = SelectedDeckIndices();
        int current = selected.Length switch
        {
            0 => 0,
            1 => selected[0],
            _ => direction > 0 ? -1 : Decks.Length
        };
        int next = (current + direction + Decks.Length) % Decks.Length;

        var challenges = PenanceConfig.EnabledChallengeIds;
        challenges.RemoveAll(IsDeckChallenge);
        if (Decks[next].Id != 0)
            challenges.Add(Decks[next].Id);
        SaveAndRefreshSelection();
    }

    private void SaveAndRefreshSelection()
    {
        RefreshSelection();
        ModConfig.SaveDebounced<PenanceConfig>();
    }

    private void RefreshSelection()
    {
        foreach (var (id, option) in _options)
            option.SetPressedNoSignal(PenanceConfig.EnabledChallengeIds.Contains(id));

        int[] selected = SelectedDeckIndices();
        if (selected.Length > 1)
        {
            SetPresetText(CharacterText("DECK_COMBINED_TITLE"),
                string.Join("\n", selected.Select(index => PresetCardTitle(Decks[index].TextNumber))));
            _deckPortrait.Texture = GD.Load<Texture2D>("res://PenanceMod/images/relics/large/ChapterOfPenance.png");
            _deckPortrait.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            return;
        }

        var deck = Decks[selected.Length == 0 ? 0 : selected[0]];
        var (title, description) = deck.Id == 0
            ? (CharacterText("DECK_STANDARD_TITLE"), CharacterText("DECK_STANDARD_DESCRIPTION"))
            : (PresetCardTitle(deck.TextNumber), PresetCardDescription(deck.TextNumber));
        SetPresetText(title, description);
        _deckPortrait.Texture = GD.Load<Texture2D>($"res://PenanceMod/images/cards/{deck.Portrait}.png");
        _deckPortrait.StretchMode = _portraitStretchMode;
    }

    private void SetPresetText(string title, string description)
    {
        _deckTitle.SetTextAutoSize(title);
        _deckDescription.SetTextAutoSize($"[center]{description}[/center]");
    }

    private static int[] SelectedDeckIndices() =>
        Enumerable.Range(1, Decks.Length - 1)
            .Where(index => PenanceConfig.EnabledChallengeIds.Contains(Decks[index].Id))
            .ToArray();

    private static bool IsDeckChallenge(int id) =>
        PenanceChallenges.Presets.Any(preset => preset.Id == id);

    private static string PresetCardTitle(int textNumber) =>
        new LocString("relics", PenanceChallenges.PresetDescriptionKey(textNumber) + ".card.title").GetFormattedText();

    private static string PresetCardDescription(int textNumber) =>
        new LocString("relics", PenanceChallenges.PresetDescriptionKey(textNumber) + ".card.description").GetFormattedText();

    private static string CharacterText(string key) =>
        new LocString("characters", $"PENANCEMOD_{key}").GetFormattedText();
}
