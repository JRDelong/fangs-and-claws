using Godot;

namespace PortalMonster.App
{
    public partial class SettingsScreenController : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";
        [Export] public NodePath CloudSaveControllerPath { get; set; } = "../../CloudSaveController";
        [Export] public NodePath MainMenuPath { get; set; } = "../MainMenu";

        private LairController _lair = null!;
        private CloudSaveController _cloudSave = null!;
        private MainMenuController _mainMenu = null!;
        private HSlider _masterVolume = null!;
        private CheckButton _muteButton = null!;
        private Label _status = null!;
        private ConfirmationDialog _resetConfirm = null!;
        private ConfirmationDialog _finalResetConfirm = null!;
        private int _masterBus = -1;

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            _cloudSave = GetNode<CloudSaveController>(CloudSaveControllerPath);
            _mainMenu = GetNode<MainMenuController>(MainMenuPath);
            _masterVolume = GetNode<HSlider>("Margin/Center/SettingsCard/SettingsContent/MasterVolumeSlider");
            _muteButton = GetNode<CheckButton>("Margin/Center/SettingsCard/SettingsContent/MuteButton");
            _status = GetNode<Label>("Margin/Center/SettingsCard/SettingsContent/StatusLabel");
            _resetConfirm = GetNode<ConfirmationDialog>("ResetConfirmDialog");
            _finalResetConfirm = GetNode<ConfirmationDialog>("FinalResetConfirmDialog");

            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/GoogleSignInButton").Pressed += SignIn;
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/LocalSaveButton").Pressed += SaveLocally;
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/CloudSaveButton").Pressed += SaveToCloud;
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/CloudLoadButton").Pressed += LoadCloudSave;
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/ResetButton").Pressed += () => _resetConfirm.PopupCentered();
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/QuitButton").Pressed += () => GetTree().Quit();
            GetNode<Button>("Margin/Center/SettingsCard/SettingsContent/CloseButton").Pressed += Close;
            _resetConfirm.Confirmed += () => _finalResetConfirm.PopupCentered();
            _finalResetConfirm.Confirmed += ResetBothSaves;

            _masterBus = AudioServer.GetBusIndex("Master");
            LoadAudioSettings();
            _masterVolume.ValueChanged += SetMasterVolume;
            _muteButton.Toggled += SetMuted;
            _cloudSave.StatusChanged += message => _status.Text = message;
            _cloudSave.CloudSaveDeleted += CompleteReset;
            Visible = false;
        }

        public void Open(bool fromGameplay)
        {
            _ = fromGameplay;
            _status.Text = _cloudSave.IsSignedIn
                ? "Google account connected. Local and cloud save controls are available."
                : "Sign in with Google to save or reset your cloud copy.";
            Visible = true;
        }

        private void Close() => Visible = false;

        public void SignIn()
        {
            _cloudSave.SignIn();
            _status.Text = _cloudSave.CurrentStatus;
        }

        private void SaveLocally()
        {
            _status.Text = _lair.SaveNow()
                ? "Game saved on this device."
                : "Create or load a monster before saving.";
        }

        private void SaveToCloud()
        {
            if (!_lair.HasLoadedLair)
            {
                _status.Text = "Create or load a monster before saving to Google Cloud.";
                return;
            }
            _cloudSave.SaveToCloud();
            _status.Text = _cloudSave.CurrentStatus;
        }

        private void LoadCloudSave()
        {
            if (!_cloudSave.IsSignedIn)
            {
                _status.Text = "Sign in with Google before loading a cloud save.";
                return;
            }
            _cloudSave.LoadFromCloud();
            _status.Text = _cloudSave.CurrentStatus;
        }

        private void ResetBothSaves()
        {
            if (!_cloudSave.IsSignedIn)
            {
                _status.Text = "Sign in with Google first so both local and cloud saves can be deleted.";
                return;
            }
            _status.Text = "Deleting Google Cloud save…";
            _cloudSave.DeleteFromCloud();
        }

        private void CompleteReset(bool success, string message)
        {
            _status.Text = message;
            if (!success)
                return;
            if (!_lair.ResetCurrentSave())
            {
                _status.Text = "Cloud save was deleted, but the local save could not be removed.";
                return;
            }
            _status.Text = "Local and Google Cloud saves deleted. Starting monster creation.";
            Visible = false;
            _mainMenu.BeginNewMonsterAfterReset();
        }

        private void LoadAudioSettings()
        {
            var config = new ConfigFile();
            config.Load("user://settings.cfg");
            float currentVolume = _masterBus >= 0 ? AudioServer.GetBusVolumeLinear(_masterBus) : 1.0f;
            bool currentMuted = _masterBus >= 0 && AudioServer.IsBusMute(_masterBus);
            double volume = (double)config.GetValue("audio", "master_volume", (double)currentVolume);
            bool muted = (bool)config.GetValue("audio", "muted", currentMuted);
            _masterVolume.Value = volume * 100.0;
            _muteButton.ButtonPressed = muted;
        }

        private void SetMasterVolume(double value)
        {
            if (_masterBus >= 0)
                AudioServer.SetBusVolumeLinear(_masterBus, (float)(value / 100.0));
            SaveAudioSettings();
        }

        private void SetMuted(bool muted)
        {
            if (_masterBus >= 0)
                AudioServer.SetBusMute(_masterBus, muted);
            SaveAudioSettings();
        }

        private void SaveAudioSettings()
        {
            var config = new ConfigFile();
            config.Load("user://settings.cfg");
            config.SetValue("audio", "master_volume", _masterVolume.Value / 100.0);
            config.SetValue("audio", "muted", _muteButton.ButtonPressed);
            config.Save("user://settings.cfg");
        }
    }
}
