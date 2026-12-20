using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class CloudSaveController : Node
    {
        [Signal] public delegate void StatusChangedEventHandler(string message);
        [Signal] public delegate void CloudSaveDeletedEventHandler(bool success, string message);
        [Export] public NodePath LairControllerPath { get; set; } = "../LairController";
        private FirebaseCloudSaveAdapter _adapter = null!;
        private LairController _lair = null!;
        public string CurrentStatus { get; private set; } = "Checking local cloud configuration…";
        public bool IsSignedIn => _adapter?.IsSignedIn ?? false;

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            _adapter = new FirebaseCloudSaveAdapter { Name = "FirebaseCloudSaveAdapter" };
            _adapter.StatusChanged += message => SetStatus(message);
            _adapter.CloudSaveLoaded += ApplyDownloadedSave;
            _adapter.CloudSaveDeleted += (success, message) => EmitSignal(SignalName.CloudSaveDeleted, success, message);
            AddChild(_adapter);
        }

        public void SignIn() => _adapter.BeginGoogleSignIn();

        public void SaveToCloud()
        {
            if (_lair.ActiveSave == null) { EmitSignal(SignalName.StatusChanged, "Create or load a monster before saving to cloud."); return; }
            _lair.SaveNow();
            _adapter.UploadSave(SaveSerializer.Serialize(_lair.ActiveSave));
        }

        public void LoadFromCloud() => _adapter.DownloadSave();
        public void DeleteFromCloud() => _adapter.DeleteCloudSave();

        private void SetStatus(string message)
        {
            CurrentStatus = message;
            EmitSignal(SignalName.StatusChanged, message);
        }

        private void ApplyDownloadedSave(string json)
        {
            if (!SaveSerializer.TryDeserialize(json, out GameSaveData? save, out string error) || save == null)
            { EmitSignal(SignalName.StatusChanged, $"Cloud save is invalid: {error}"); return; }
            _lair.LoadSerializedSave(save, out error);
            EmitSignal(SignalName.StatusChanged, string.IsNullOrEmpty(error) ? $"Loaded cloud save for {save.Monster.Name}." : error);
        }
    }
}
