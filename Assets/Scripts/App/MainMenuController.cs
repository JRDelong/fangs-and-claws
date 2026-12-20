using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class MainMenuController : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";
        [Export] public NodePath GameHudPath { get; set; } = "../GameHud";
        [Export] public NodePath CreationScreenPath { get; set; } = "../Control";
        [Export] public NodePath GameHudBinderPath { get; set; } = "../GameHud";
        [Export] public NodePath SettingsScreenPath { get; set; } = "../SettingsScreen";

        private LairController _lair = null!;
        private Control _gameHud = null!;
        private Control _creationScreen = null!;
        private GameHudBinder _gameHudBinder = null!;
        private SettingsScreenController _settingsScreen = null!;
        private Button _profileButton = null!;
        private Label _saveStatus = null!;
        private Label _profileName = null!;
        private Label _profileStage = null!;
        private TextureRect _profileImage = null!;

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            _gameHud = GetNode<Control>(GameHudPath);
            _creationScreen = GetNode<Control>(CreationScreenPath);
            _gameHudBinder = GetNode<GameHudBinder>(GameHudBinderPath);
            _settingsScreen = GetNode<SettingsScreenController>(SettingsScreenPath);

            _profileButton = GetNode<Button>("Margin/Center/MenuCard/MenuContent/ProfileButton");
            _saveStatus = GetNode<Label>("Margin/Center/MenuCard/MenuContent/SaveStatusLabel");
            _profileName = GetNode<Label>("Margin/Center/MenuCard/MenuContent/ProfileButton/ProfileContent/ProfileText/ProfileName");
            _profileStage = GetNode<Label>("Margin/Center/MenuCard/MenuContent/ProfileButton/ProfileContent/ProfileText/ProfileStage");
            _profileImage = GetNode<TextureRect>("Margin/Center/MenuCard/MenuContent/ProfileButton/ProfileContent/ProfileImage");

            GetNode<Button>("Margin/Center/MenuCard/MenuContent/NewGameButton").Pressed += StartNewGame;
            _profileButton.Pressed += ContinueGame;
            GetNode<Button>("Margin/Center/MenuCard/MenuContent/OptionsButton").Pressed += OpenSettings;
            GetNode<Button>("Margin/Center/MenuCard/MenuContent/GoogleSignInButton").Pressed += OpenGoogleSignIn;

            RefreshProfile();
            _gameHud.Visible = false;
            _creationScreen.Visible = false;
            Visible = true;
        }

        private void RefreshProfile()
        {
            GameSaveData? save = _lair.ActiveSave;
            _profileButton.Disabled = save == null;
            if (save == null)
            {
                _profileName.Text = "No Monster Created";
                _profileStage.Text = "Create your first creature";
                _saveStatus.Text = "Begin a new creature’s story";
                _profileImage.Texture = GD.Load<Texture2D>("res://Assets/UI/monster_profile_placeholder.svg");
                return;
            }

            _profileName.Text = save.Monster.Name;
            _profileStage.Text = $"{save.Monster.FamilyId}  ·  Evolution Stage {save.Monster.EvolutionStage}  ·  Tap to continue";
            _saveStatus.Text = "Your lair is ready to continue";
            string familyId = save.Monster.FamilyId.ToLowerInvariant();
            string bodyPath = $"res://Art/Monsters/Bodies/{familyId}.png";
            string chassisPath = $"res://Art/Monsters/Bodies/chassis_{save.CurrentChassis.ToString().ToLowerInvariant()}.png";
            _profileImage.Texture = ResourceLoader.Exists(bodyPath)
                ? GD.Load<Texture2D>(bodyPath)
                : ResourceLoader.Exists(chassisPath)
                    ? GD.Load<Texture2D>(chassisPath)
                    : GD.Load<Texture2D>("res://Assets/UI/monster_profile_placeholder.svg");
            if (_profileImage.Texture != null && _lair.BodyTint.HasValue)
                _profileImage.Modulate = _lair.BodyTint.Value;
        }

        private void StartNewGame()
        {
            _gameHud.Visible = false;
            _creationScreen.Visible = true;
            Visible = false;
        }

        private void ContinueGame()
        {
            if (!_lair.HasLoadedLair)
                return;

            _creationScreen.Visible = false;
            _gameHud.Visible = true;
            Visible = false;
            _gameHudBinder.ResumeCurrentLocation();
        }

        private void OpenSettings() => _settingsScreen.Open(false);

        private void OpenGoogleSignIn()
        {
            _settingsScreen.Open(false);
            _settingsScreen.SignIn();
        }

        public void OpenGameplaySettings() => _settingsScreen.Open(true);

        public void BeginNewMonsterAfterReset()
        {
            _gameHud.Visible = false;
            _creationScreen.Visible = true;
            RefreshProfile();
            Visible = false;
        }
    }
}
