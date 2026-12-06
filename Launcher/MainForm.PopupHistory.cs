using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace ErrorReportLauncher
{
    public sealed partial class MainForm
    {
        private const int PopupHistoryLimit = 50;
        private readonly List<(PopupDefinition[] Popups, int Selection)> _popupUndo = new();
        private readonly List<(PopupDefinition[] Popups, int Selection)> _popupRedo = new();

        private (PopupDefinition[] Popups, int Selection) CapturePopupList() =>
            (_popups.Select(popup => popup.Clone()).ToArray(), _projectMode == ProjectMode.CppFlow
                ? _flowPage.SelectedPopupIndex : _selectedSequenceIndex);

        private void RecordPopupChange()
        {
            if (_popupUndo.Count == PopupHistoryLimit) _popupUndo.RemoveAt(0);
            _popupUndo.Add(CapturePopupList());
            _popupRedo.Clear();
        }

        private bool RestorePopupList(bool redo)
        {
            var history = redo ? _popupRedo : _popupUndo;
            if (!_projectMode.HasValue || _flowPage.IsCompiling || history.Count == 0) return false;

            var snapshot = history[history.Count - 1];
            (redo ? _popupUndo : _popupRedo).Add(CapturePopupList());
            history.RemoveAt(history.Count - 1);
            _popups.Clear();
            _popups.AddRange(snapshot.Popups);
            RefreshList(snapshot.Selection);
            MarkProjectChanged();
            return true;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            bool undo = keyData == (Keys.Control | Keys.Z);
            bool redo = keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z);
            if ((undo || redo) && !_logFolder.Focused && !_flowPage.HasTextInputFocus && RestorePopupList(redo))
            {
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }
    }
}
