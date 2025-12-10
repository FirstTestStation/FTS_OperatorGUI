using ICSharpCode.AvalonEdit;
using System.Windows.Automation.Peers;

namespace FTS_OperatorGUI
{
    public class NoAutomationTextEditor : TextEditor
    {
        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new NoAutomationPeer(this);
        }

        private class NoAutomationPeer : FrameworkElementAutomationPeer
        {
            public NoAutomationPeer(NoAutomationTextEditor owner) : base(owner) { }

            // Exclude from ControlView / ContentView / keyboard focus in UIA
            protected override bool IsControlElementCore() => false;
            protected override bool IsContentElementCore() => false;
            protected override bool IsKeyboardFocusableCore() => false;
            // Return empty name so UIA won't complain about NameNotNull on this element
            protected override string GetNameCore() => string.Empty;

            protected override List<AutomationPeer> GetChildrenCore() => new List<AutomationPeer>();

        }
    }
}
