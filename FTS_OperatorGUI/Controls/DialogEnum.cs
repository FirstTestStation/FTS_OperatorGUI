using System;

namespace FTS_OperatorGUI.Controls
{
    /// <summary>
    /// Multi-button flag enum (requested button set).
    /// </summary>
    [Flags]
    public enum DialogButtons
    {
        None = 0,
        Ok = 1 << 0,
        Cancel = 1 << 1,
        Yes = 1 << 2,
        No = 1 << 3,
        Abort = 1 << 4,
        Retry = 1 << 5,
        Ignore = 1 << 6,

        OkCancel = Ok | Cancel,
        YesNo = Yes | No,
        YesNoCancel = Yes | No | Cancel,
        AbortRetryIgnore = Abort | Retry | Ignore
    }

    public enum DialogButton
    {
        None = 0,
        Ok,
        Cancel,
        Yes,
        No,
        Abort,
        Retry,
        Ignore
    }

}
