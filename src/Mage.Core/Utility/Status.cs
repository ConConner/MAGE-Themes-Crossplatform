using System;

namespace mage
{
    /// <summary>
    /// Tracks "unsaved changes" and reports it to the UI. Toolkit free: the UI passes callbacks that set the status text
    /// and enable/disable the apply button(s) (see mage.UI.StatusAdapter in the desktop project).
    /// </summary>
    public class Status
    {
        public bool UnsavedChanges { get; private set; }
        private Action<string> setStatusText;
        private Action<bool> setApplyEnabled;

        /// <param name="setStatusText">Called with the new status text (may be null).</param>
        /// <param name="setApplyEnabled">Called with true/false to enable/disable the apply button(s) (may be null).</param>
        public Status(Action<string> setStatusText, Action<bool> setApplyEnabled = null)
        {
            this.setStatusText = setStatusText;
            this.setApplyEnabled = setApplyEnabled;
            UnsavedChanges = false;
        }

        public void ChangeMade()
        {
            if (!UnsavedChanges)
            {
                UnsavedChanges = true;
                SetText("Unsaved changes");
                ToggleApplyButton(true);
            }
        }

        public void LoadNew()
        {
            if (UnsavedChanges)
            {
                UnsavedChanges = false;
                SetText("Changes discarded");
                ToggleApplyButton(false);
            }
            else
            {
                SetText("");
            }
        }

        public void Save()
        {
            if (UnsavedChanges)
            {
                UnsavedChanges = false;
                SetText("Changes saved");
                ToggleApplyButton(false);
            }
            else
            {
                SetText("No changes to save");
            }
        }

        public void Import()
        {
            UnsavedChanges = false;
            SetText("Changes saved");
            ToggleApplyButton(false);
        }

        private void SetText(string text) => setStatusText?.Invoke(text);

        private void ToggleApplyButton(bool enable) => setApplyEnabled?.Invoke(enable);
    }
}
