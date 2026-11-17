using Landlord.Services.Save;
using UnityEditor;
using UnityEngine;

namespace Landlord.EditorTools
{
    /// <summary>Editor shortcuts for the player's save in Application.persistentDataPath (S2-7).</summary>
    public static class SaveMenu
    {
        [MenuItem("Landlord/Save/Delete Save (start over)")]
        public static void DeleteSave()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[SaveMenu] Stop Play Mode first: the running game would save again on quit.");
                return;
            }
            new FileSaveService(Application.persistentDataPath).Delete();
            Debug.Log("[SaveMenu] Save deleted from " + Application.persistentDataPath);
        }

        [MenuItem("Landlord/Save/Open Save Folder")]
        public static void OpenFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);
    }
}
