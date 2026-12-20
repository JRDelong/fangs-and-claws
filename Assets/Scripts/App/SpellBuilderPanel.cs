using Godot;
using PortalMonster.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.App
{
    public partial class SpellBuilderPanel : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";

        private readonly HashSet<string> _selectedTagIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SpellTagGroup> _groups = new(StringComparer.OrdinalIgnoreCase);
        private LairController? _lair;
        private SpellBuilderEngine? _builder;
        private LineEdit _nameEdit = null!;
        private TextEdit _descriptionEdit = null!;
        private OptionButton _categoryOption = null!;
        private VBoxContainer _tagList = null!;
        private Label _selectionLabel = null!;
        private Label _messageLabel = null!;

        public override void _Ready()
        {
            _lair = GetNodeOrNull<LairController>(LairControllerPath);
            _groups.Clear();
            foreach (var group in GameDataLoader.LoadSpellTagGroups())
                _groups[group.Key] = group.Value;
            _builder = new SpellBuilderEngine(_groups);

            var content = GetNode("Margin/Scroll/PageCard/Content");
            _nameEdit = content.GetNode<LineEdit>("NameEdit");
            _descriptionEdit = content.GetNode<TextEdit>("DescriptionEdit");
            _categoryOption = content.GetNode<OptionButton>("CategoryOption");
            _tagList = content.GetNode<VBoxContainer>("TagList");
            _selectionLabel = content.GetNode<Label>("SelectionLabel");
            _messageLabel = content.GetNode<Label>("MessageLabel");
            _selectionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;

            foreach (var group in _groups.OrderBy(group => group.Value.DisplayName))
            {
                _categoryOption.AddItem(group.Value.DisplayName);
                _categoryOption.SetItemMetadata(_categoryOption.ItemCount - 1, group.Key);
            }
            _categoryOption.ItemSelected += OnCategorySelected;
            content.GetNode<Button>("BuildButton").Pressed += BuildAndSaveSpell;
            content.GetNode<Button>("CloseButton").Pressed += () => Visible = false;

            if (_categoryOption.ItemCount > 0)
                PopulateTags(_categoryOption.GetItemMetadata(0).AsString());
            RefreshSelectionLabel();
        }

        public void Open() => Visible = true;

        private void OnCategorySelected(long index)
        {
            if (index < 0 || index >= _categoryOption.ItemCount)
                return;
            PopulateTags(_categoryOption.GetItemMetadata((int)index).AsString());
        }

        private void PopulateTags(string categoryId)
        {
            foreach (Node child in _tagList.GetChildren())
                child.QueueFree();

            if (!_groups.TryGetValue(categoryId, out SpellTagGroup? group))
                return;

            string normalizedCategoryId = ToIdPart(categoryId);
            foreach (string tagName in group.Tags)
            {
                string tagId = $"{normalizedCategoryId}.{ToIdPart(tagName)}";
                var check = new CheckBox
                {
                    Text = tagName,
                    ButtonPressed = _selectedTagIds.Contains(tagId),
                    CustomMinimumSize = new Vector2(0, 48)
                };
                check.Toggled += pressed =>
                {
                    if (pressed)
                        _selectedTagIds.Add(tagId);
                    else
                        _selectedTagIds.Remove(tagId);
                    RefreshSelectionLabel();
                };
                _tagList.AddChild(check);
            }
        }

        private void BuildAndSaveSpell()
        {
            if (_builder == null)
                return;

            SpellCreationResult result = _builder.BuildSpell(
                _nameEdit.Text,
                _selectedTagIds,
                _descriptionEdit.Text);

            if (!result.Success || result.Spell == null)
            {
                _messageLabel.Text = string.Join("\n", result.Errors);
                return;
            }

            if (_lair?.ActiveSave == null)
            {
                _messageLabel.Text = "Spell draft created. Create a monster to save it to that character.";
                return;
            }

            _lair.ActiveSave.Monster.Spells.Add(result.Spell);
            if (!_lair.SaveNow())
            {
                _lair.ActiveSave.Monster.Spells.Remove(result.Spell);
                _messageLabel.Text = "Could not save the spell to this monster.";
                return;
            }

            _messageLabel.Text = result.Guidance.Count == 0
                ? $"Saved {result.Spell.Name} to the active monster."
                : $"Saved {result.Spell.Name}. " + string.Join(" ", result.Guidance);
            RefreshSelectionLabel();
        }

        private void RefreshSelectionLabel()
        {
            if (_selectedTagIds.Count == 0 || _builder == null)
            {
                _selectionLabel.Text = "Selected tags: none";
                return;
            }

            string names = string.Join(", ", _builder.GetAvailableTags()
                .Where(tag => _selectedTagIds.Contains(tag.TagId))
                .Select(tag => $"{tag.CategoryName}: {tag.DisplayName}"));
            _selectionLabel.Text = $"Selected tags: {names}";
        }

        private static string ToIdPart(string value) => new string(
            value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }
}
