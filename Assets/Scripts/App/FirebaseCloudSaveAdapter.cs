using Godot;

namespace PortalMonster.App
{
    /// <summary>Cloud-save adapter over the GodotFirebaseAndroid native Firebase Auth and Firestore SDK plugin.</summary>
    public partial class FirebaseCloudSaveAdapter : Node
    {
        [Signal] public delegate void StatusChangedEventHandler(string message);
        [Signal] public delegate void SignedInEventHandler(string email);
        [Signal] public delegate void CloudSaveLoadedEventHandler(string saveJson);
        [Signal] public delegate void CloudSaveDeletedEventHandler(bool success, string message);

        private GodotObject? _auth;
        private GodotObject? _firestore;
        private string _userId = "";
        private string _email = "";
        private string _saveCollection = "playerSaves";
        private bool _loadingSave;

        public bool IsSignedIn => !string.IsNullOrWhiteSpace(_userId);

        public override void _Ready()
        {
            LoadLocalConfig();
            Node? firebase = GetNodeOrNull<Node>("/root/Firebase");
            if (firebase == null)
            {
                EmitSignal(SignalName.StatusChanged, "Firebase SDK plugin is not active. Enable GodotFirebaseAndroid and set up the Android Gradle build.");
                return;
            }

            Variant authValue = firebase.Get("auth");
            Variant firestoreValue = firebase.Get("firestore");
            _auth = authValue.AsGodotObject();
            _firestore = firestoreValue.AsGodotObject();
            if (_auth == null || _firestore == null)
            {
                EmitSignal(SignalName.StatusChanged, "Firebase Auth or Firestore could not initialize.");
                return;
            }

            _auth.Connect("auth_success", Callable.From<Godot.Collections.Dictionary>(OnAuthSuccess));
            _auth.Connect("auth_failure", Callable.From<string>(OnAuthFailure));
            _firestore.Connect("write_task_completed", Callable.From<Godot.Collections.Dictionary>(OnWriteCompleted));
            _firestore.Connect("get_task_completed", Callable.From<Godot.Collections.Dictionary>(OnGetCompleted));
            _firestore.Connect("delete_task_completed", Callable.From<Godot.Collections.Dictionary>(OnDeleteCompleted));

            if (OS.GetName() == "Android" && Engine.HasSingleton("GodotFirebaseAndroid") && _auth.Call("is_signed_in").AsBool())
                SetSignedInUser(_auth.Call("get_current_user_data").AsGodotDictionary());
            else
                EmitSignal(SignalName.StatusChanged, "Firebase SDK is ready. Sign in with Google to connect cloud saves.");
        }

        public void BeginGoogleSignIn()
        {
            if (_auth == null) { EmitSignal(SignalName.StatusChanged, "Firebase SDK is not initialized. Set up the Android Gradle build and reload the project."); return; }
            if (OS.GetName() != "Android" || !Engine.HasSingleton("GodotFirebaseAndroid"))
            {
                EmitSignal(SignalName.StatusChanged, "Google sign-in is available in an Android build with the Firebase plugin enabled.");
                return;
            }
            EmitSignal(SignalName.StatusChanged, "Opening Google sign-in…");
            _auth.Call("sign_in_with_google");
        }

        public void UploadSave(string saveJson)
        {
            if (!RequireSignIn() || _firestore == null) return;
            var data = new Godot.Collections.Dictionary { ["saveJson"] = saveJson };
            _firestore.Call("set_document", _saveCollection, _userId, data, false);
            EmitSignal(SignalName.StatusChanged, "Uploading cloud save…");
        }

        public void DownloadSave()
        {
            if (!RequireSignIn() || _firestore == null) return;
            _loadingSave = true;
            _firestore.Call("get_document", _saveCollection, _userId);
            EmitSignal(SignalName.StatusChanged, "Downloading cloud save…");
        }

        public void DeleteCloudSave()
        {
            if (!RequireSignIn() || _firestore == null)
            {
                EmitSignal(SignalName.CloudSaveDeleted, false, "Sign in with Google before resetting the cloud save.");
                return;
            }
            _firestore.Call("delete_document", _saveCollection, _userId);
            EmitSignal(SignalName.StatusChanged, "Deleting Google Cloud save…");
        }

        private bool RequireSignIn()
        {
            if (IsSignedIn) return true;
            EmitSignal(SignalName.StatusChanged, "Sign in with Google before using cloud saves.");
            return false;
        }

        private void LoadLocalConfig()
        {
            const string path = "res://Assets/Config/cloud_save_config.local.json";
            if (!FileAccess.FileExists(path)) return;
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null) return;
            Variant parsed = Json.ParseString(file.GetAsText());
            if (parsed.VariantType != Variant.Type.Dictionary) return;
            Godot.Collections.Dictionary config = parsed.AsGodotDictionary();
            if (config.ContainsKey("saveCollection") && !string.IsNullOrWhiteSpace(config["saveCollection"].AsString()))
                _saveCollection = config["saveCollection"].AsString();
        }

        private void OnAuthSuccess(Godot.Collections.Dictionary userData)
        {
            SetSignedInUser(userData);
            if (IsSignedIn)
                EmitSignal(SignalName.StatusChanged, $"Signed in as {_email}. Cloud save is available.");
            else
                EmitSignal(SignalName.StatusChanged, "Firebase sign-in succeeded but did not return a user ID.");
        }

        private void SetSignedInUser(Godot.Collections.Dictionary userData)
        {
            _userId = userData.ContainsKey("uid") ? userData["uid"].AsString() : "";
            _email = userData.ContainsKey("email") ? userData["email"].AsString() : "Google account";
            if (IsSignedIn) EmitSignal(SignalName.SignedIn, _email);
        }

        private void OnAuthFailure(string message) => EmitSignal(SignalName.StatusChanged, $"Google sign-in failed: {message}");

        private void OnWriteCompleted(Godot.Collections.Dictionary result)
        {
            bool success = result.ContainsKey("status") && result["status"].AsBool();
            if (success) EmitSignal(SignalName.StatusChanged, "Cloud save uploaded.");
            else EmitSignal(SignalName.StatusChanged, $"Cloud save failed: {ReadString(result, "error", "Firestore write failed.")}");
        }

        private void OnGetCompleted(Godot.Collections.Dictionary result)
        {
            if (!_loadingSave) return;
            _loadingSave = false;
            if (!result.ContainsKey("status") || !result["status"].AsBool())
            {
                EmitSignal(SignalName.StatusChanged, $"Could not load cloud save: {ReadString(result, "error", "No save found for this account.")}");
                return;
            }
            if (!result.ContainsKey("data") || result["data"].VariantType != Variant.Type.Dictionary)
            {
                EmitSignal(SignalName.StatusChanged, "This account does not have a cloud save yet.");
                return;
            }
            Godot.Collections.Dictionary data = result["data"].AsGodotDictionary();
            if (!data.ContainsKey("saveJson"))
            {
                EmitSignal(SignalName.StatusChanged, "This account does not have a cloud save yet.");
                return;
            }
            EmitSignal(SignalName.CloudSaveLoaded, data["saveJson"].AsString());
            EmitSignal(SignalName.StatusChanged, "Cloud save downloaded.");
        }

        private void OnDeleteCompleted(Godot.Collections.Dictionary result)
        {
            bool success = result.ContainsKey("status") && result["status"].AsBool();
            string message = success
                ? "Google Cloud save deleted."
                : $"Could not delete Google Cloud save: {ReadString(result, "error", "Firestore delete failed.")}";
            EmitSignal(SignalName.StatusChanged, message);
            EmitSignal(SignalName.CloudSaveDeleted, success, message);
        }

        private static string ReadString(Godot.Collections.Dictionary values, string key, string fallback) =>
            values.ContainsKey(key) && !string.IsNullOrWhiteSpace(values[key].AsString()) ? values[key].AsString() : fallback;

        public override void _ExitTree()
        {
            if (_auth != null)
            {
                _auth.Disconnect("auth_success", Callable.From<Godot.Collections.Dictionary>(OnAuthSuccess));
                _auth.Disconnect("auth_failure", Callable.From<string>(OnAuthFailure));
            }
            if (_firestore != null)
            {
                _firestore.Disconnect("write_task_completed", Callable.From<Godot.Collections.Dictionary>(OnWriteCompleted));
                _firestore.Disconnect("get_task_completed", Callable.From<Godot.Collections.Dictionary>(OnGetCompleted));
                _firestore.Disconnect("delete_task_completed", Callable.From<Godot.Collections.Dictionary>(OnDeleteCompleted));
            }
        }
    }
}
