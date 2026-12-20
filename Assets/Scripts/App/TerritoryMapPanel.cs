using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class TerritoryMapPanel : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";

        private static readonly Dictionary<string, Color> BiomeColors = new(StringComparer.OrdinalIgnoreCase)
        {
            ["forest"] = new Color(0.10f, 0.28f, 0.17f),
            ["mountains"] = new Color(0.25f, 0.28f, 0.32f),
            ["shore"] = new Color(0.12f, 0.28f, 0.36f),
            ["urban"] = new Color(0.30f, 0.20f, 0.19f),
            ["ruins"] = new Color(0.34f, 0.27f, 0.15f),
            ["cave"] = new Color(0.22f, 0.19f, 0.30f),
            ["swamp"] = new Color(0.20f, 0.28f, 0.16f)
        };

        private static readonly Dictionary<string, string> BiomeCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["forest"] = "FO", ["mountains"] = "MT", ["shore"] = "SH", ["urban"] = "UR",
            ["ruins"] = "RU", ["cave"] = "CA", ["swamp"] = "SW"
        };

        private LairController _lair = null!;
        private GridContainer _tileGrid = null!;
        private Label _monsterLabel = null!;
        private Label _detailLabel = null!;
        private Label _statusLabel = null!;
        private Button _claimButton = null!;
        private Button _exploreButton = null!;
        private Button _enterPortalButton = null!;
        private int _selectedX = TerritoryGridState.StartX;
        private int _selectedY = TerritoryGridState.StartY;

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            Node content = GetNode("Margin/Scroll/PageCard/Content");
            _tileGrid = FindPart<GridContainer>(content, "TileGrid");
            _monsterLabel = FindPart<Label>(content, "MonsterLabel");
            _detailLabel = FindPart<Label>(content, "DetailLabel");
            _statusLabel = FindPart<Label>(content, "StatusLabel");
            _claimButton = FindPart<Button>(content, "ClaimButton");
            _exploreButton = FindPart<Button>(content, "ExploreButton");
            _enterPortalButton = FindPart<Button>(content, "EnterPortalButton");
            FindPart<Button>(content, "CloseButton").Pressed += () => _lair.SetCurrentLocation(GameLocation.Lair);
            _enterPortalButton.Pressed += () => _lair.SetCurrentLocation(GameLocation.HumanWorld);
            _claimButton.Pressed += ClaimSelectedTile;
            _exploreButton.Pressed += MoveToSelectedTile;

            _lair.LairChanged += RefreshMap;
            _lair.ActionFailed += message => _statusLabel.Text = message;
            RefreshMap();
        }

        public void Open()
        {
            if (_lair.ActiveSave != null)
            {
                TerritoryGridState map = _lair.GetTerritoryMapState();
                _selectedX = map.PlayerX;
                _selectedY = map.PlayerY;
            }
            RefreshMap();
            Visible = true;
        }

        private static T FindPart<T>(Node root, string name) where T : Node
        {
            Node? node = root.FindChild(name, recursive: true, owned: false);
            return node as T ?? throw new InvalidOperationException($"Territory map scene is missing {typeof(T).Name} '{name}'.");
        }

        private void RefreshMap()
        {
            foreach (Node child in _tileGrid.GetChildren())
                child.QueueFree();

            GameSaveData? save = _lair.ActiveSave;
            if (save == null)
            {
                _monsterLabel.Text = "Create a monster to reveal its first territory.";
                _detailLabel.Text = string.Empty;
                _claimButton.Disabled = true;
                _exploreButton.Disabled = true;
                _enterPortalButton.Disabled = true;
                _statusLabel.Text = string.Empty;
                return;
            }

            MonsterFamilyDef? family = GameDataLoader.LoadFamilies($"{GameDataLoader.DataRoot}/Families")
                .FirstOrDefault(item => string.Equals(item.FamilyId, save.Monster.FamilyId, StringComparison.OrdinalIgnoreCase));
            if (family == null)
            {
                _monsterLabel.Text = "Could not load this monster's habitat preferences.";
                _detailLabel.Text = string.Empty;
                _claimButton.Disabled = true;
                _exploreButton.Disabled = true;
                _enterPortalButton.Disabled = true;
                _statusLabel.Text = string.Empty;
                return;
            }

            TerritoryGridState map = _lair.GetTerritoryMapState();
            _enterPortalButton.Disabled = string.IsNullOrWhiteSpace(save.Lair.TerritoryId);
            if (_selectedX < 0 || _selectedX >= TerritoryGridState.MapWidth || _selectedY < 0 || _selectedY >= TerritoryGridState.MapHeight)
            {
                _selectedX = map.PlayerX;
                _selectedY = map.PlayerY;
            }
            _tileGrid.Columns = TerritoryGridState.MapWidth;
            _monsterLabel.Text = $"{save.Monster.Name}  |  {map.ExploredCellIds.Count} squares charted  |  '@' marks your position";

            for (int y = 0; y < TerritoryGridState.MapHeight; y++)
            {
                for (int x = 0; x < TerritoryGridState.MapWidth; x++)
                    AddMapTile(map, family, x, y);
            }

            UpdateSelection(map, family, save.Lair.TerritoryId);
        }

        private void AddMapTile(TerritoryGridState map, MonsterFamilyDef family, int x, int y)
        {
            bool explored = map.IsExplored(x, y);
            bool current = x == map.PlayerX && y == map.PlayerY;
            bool selected = x == _selectedX && y == _selectedY;
            bool adjacent = Math.Abs(x - map.PlayerX) + Math.Abs(y - map.PlayerY) == 1;
            TerritoryBiomeDef biome = TerritoryGridGenerator.GetBiomeAt(map, x, y);
            bool comfortable = family.PreferredTerrains.Contains(biome.Id, StringComparer.OrdinalIgnoreCase);

            var tile = new Button
            {
                Text = !explored ? (adjacent ? "?" : "·") : current ? "@" : BiomeCodes.GetValueOrDefault(biome.Id, "??"),
                CustomMinimumSize = new Vector2(52, 52),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Disabled = !explored && !adjacent,
                FocusMode = FocusModeEnum.None,
                TooltipText = !explored
                    ? adjacent ? "Uncharted ground. Select this tile to explore it." : "Uncharted and out of reach."
                    : $"{biome.DisplayName} at {x + 1},{y + 1}{(comfortable ? " - favored terrain" : string.Empty)}{(current ? " - you are here" : string.Empty)}"
            };
            Color baseColor = explored ? BiomeColors.GetValueOrDefault(biome.Id, new Color(0.13f, 0.15f, 0.15f)) : new Color(0.055f, 0.07f, 0.08f);
            Color border = selected ? new Color(0.97f, 0.72f, 0.31f) : current ? new Color(0.45f, 0.89f, 0.63f) : new Color(0.25f, 0.31f, 0.3f);
            tile.AddThemeStyleboxOverride("normal", CreateTileStyle(baseColor, border, selected ? 3 : 1));
            tile.AddThemeStyleboxOverride("hover", CreateTileStyle(baseColor.Lightened(0.12f), new Color(0.85f, 0.7f, 0.4f), 2));
            tile.AddThemeStyleboxOverride("pressed", CreateTileStyle(baseColor.Lightened(0.18f), new Color(0.98f, 0.8f, 0.43f), 2));
            tile.AddThemeStyleboxOverride("disabled", CreateTileStyle(new Color(0.045f, 0.05f, 0.06f), new Color(0.12f, 0.14f, 0.15f), 1));
            tile.AddThemeColorOverride("font_color", !explored ? new Color(0.48f, 0.58f, 0.55f) : comfortable ? new Color(0.82f, 0.95f, 0.72f) : new Color(0.9f, 0.87f, 0.76f));
            tile.AddThemeFontSizeOverride("font_size", current ? 24 : 16);
            tile.Pressed += () =>
            {
                _selectedX = x;
                _selectedY = y;
                RefreshMap();
            };
            _tileGrid.AddChild(tile);
        }

        private static StyleBoxFlat CreateTileStyle(Color background, Color border, int borderWidth) => new()
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 1,
            ContentMarginTop = 1,
            ContentMarginRight = 1,
            ContentMarginBottom = 1
        };

        private void UpdateSelection(TerritoryGridState map, MonsterFamilyDef family, string currentTerritoryId)
        {
            TerritoryBiomeDef biome = TerritoryGridGenerator.GetBiomeAt(map, _selectedX, _selectedY);
            bool explored = map.IsExplored(_selectedX, _selectedY);
            bool atPlayer = _selectedX == map.PlayerX && _selectedY == map.PlayerY;
            bool adjacent = Math.Abs(_selectedX - map.PlayerX) + Math.Abs(_selectedY - map.PlayerY) == 1;
            bool comfortable = family.PreferredTerrains.Contains(biome.Id, StringComparer.OrdinalIgnoreCase);
            bool claimed = !string.IsNullOrWhiteSpace(currentTerritoryId);
            string comfort = comfortable ? "Favored habitat" : "Uncomfortable habitat";

            if (!explored)
            {
                _detailLabel.Text = $"Uncharted square ({_selectedX + 1}, {_selectedY + 1})\nA neighboring wilderness tile waits beyond the edge of your map.";
                _claimButton.Text = "Claim This Territory";
                _claimButton.Disabled = true;
                _exploreButton.Text = "Explore This Square";
                _exploreButton.Disabled = !claimed || !adjacent;
                _statusLabel.Text = claimed ? "Select a '?' beside '@' to explore one square." : "Choose your starting territory at '@' before exploring.";
                return;
            }

            string position = atPlayer ? "You are here" : adjacent ? "Adjacent path" : "Charted land";
            string home = string.Equals(currentTerritoryId, biome.Id, StringComparison.OrdinalIgnoreCase) ? "\nCurrent lair biome" : string.Empty;
            _detailLabel.Text = $"{biome.DisplayName}  |  {comfort}\nGrid {(_selectedX + 1):00}, {(_selectedY + 1):00}  |  {position}{home}\n{biome.MapDescription}";
            _claimButton.Text = claimed ? $"Set {biome.DisplayName} as Lair Territory" : $"Claim {biome.DisplayName} as Starting Territory";
            _claimButton.Disabled = !atPlayer;
            _exploreButton.Text = atPlayer ? "Choose a Neighbor to Explore" : adjacent ? "Travel Here" : "Travel One Square at a Time";
            _exploreButton.Disabled = !claimed || !adjacent;
            if (atPlayer)
                _statusLabel.Text = claimed ? "Choose an adjacent '?' to uncover new land or a known tile to travel." : "Claim this square to establish your monster's starting lair territory.";
        }

        private void ClaimSelectedTile()
        {
            GameSaveData? save = _lair.ActiveSave;
            if (save == null) return;
            TerritoryGridState map = _lair.GetTerritoryMapState();
            if (_selectedX != map.PlayerX || _selectedY != map.PlayerY) return;

            TerritoryBiomeDef biome = TerritoryGridGenerator.GetBiomeAt(map, _selectedX, _selectedY);
            if (_lair.SelectTerritory(biome.Id))
                _statusLabel.Text = $"{biome.DisplayName} claimed. Choose a neighboring square to explore.";
        }

        private void MoveToSelectedTile()
        {
            if (_lair.TryMoveOnTerritoryGrid(_selectedX, _selectedY, out bool newlyExplored))
            {
                TerritoryGridState map = _lair.GetTerritoryMapState();
                _selectedX = map.PlayerX;
                _selectedY = map.PlayerY;
                TerritoryBiomeDef biome = TerritoryGridGenerator.GetBiomeAt(map, _selectedX, _selectedY);
                _statusLabel.Text = newlyExplored
                    ? $"Discovered {biome.DisplayName} at grid {_selectedX + 1},{_selectedY + 1}."
                    : $"Traveled to known {biome.DisplayName} ground.";
                RefreshMap();
            }
        }
    }
}
