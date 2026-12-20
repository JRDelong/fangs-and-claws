// Assets/Scripts/App/GodotSaveStore.cs
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public static class GodotSaveStore
    {
        public const string DefaultSavePath = "user://save.json";
        private const string TempSavePath = "user://save.json.tmp";

        public static bool Save(GameSaveData data, Color? bodyTint = null, string path = DefaultSavePath)
        {
            if (bodyTint.HasValue)
                data.BodyTintHex = "#" + bodyTint.Value.ToHtml(includeAlpha: true);

            string json = SaveSerializer.Serialize(data);

            using (var file = FileAccess.Open(TempSavePath, FileAccess.ModeFlags.Write))
            {
                if (file == null)
                {
                    GD.PushError($"Failed to open '{TempSavePath}': {FileAccess.GetOpenError()}");
                    return false;
                }
                file.StoreString(json);
            }

            string absTemp = ProjectSettings.GlobalizePath(TempSavePath);
            string absTarget = ProjectSettings.GlobalizePath(path);
            Error err = DirAccess.RenameAbsolute(absTemp, absTarget);
            if (err != Error.Ok)
            {
                GD.PushError($"Failed to finalize save file '{path}': {err}");
                return false;
            }

            return true;
        }

        public static bool TryLoad(
            out GameSaveData? data,
            out Color? bodyTint,
            out string error,
            string path = DefaultSavePath)
        {
            data = null;
            bodyTint = null;

            if (!FileAccess.FileExists(path))
            {
                error = "No save file found.";
                return false;
            }

            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null)
            {
                error = $"Failed to read '{path}': {FileAccess.GetOpenError()}";
                return false;
            }

            string json = file.GetAsText();
            if (!SaveSerializer.TryDeserialize(json, out data, out error) || data == null)
                return false;

            if (!string.IsNullOrWhiteSpace(data.BodyTintHex) && Color.HtmlIsValid(data.BodyTintHex))
                bodyTint = Color.FromHtml(data.BodyTintHex);

            return true;
        }

        public static bool Delete(string path = DefaultSavePath)
        {
            string absolutePath = ProjectSettings.GlobalizePath(path);
            if (FileAccess.FileExists(path))
            {
                Error error = DirAccess.RemoveAbsolute(absolutePath);
                if (error != Error.Ok)
                {
                    GD.PushError($"Failed to remove save file '{path}': {error}");
                    return false;
                }
            }

            string tempPath = ProjectSettings.GlobalizePath(TempSavePath);
            if (FileAccess.FileExists(TempSavePath))
                DirAccess.RemoveAbsolute(tempPath);
            return true;
        }
    }
}

