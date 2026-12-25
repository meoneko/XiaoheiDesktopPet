using System.Runtime.InteropServices;

namespace XiaoheiDesktopPet.Services;

// The COM client by hand: unlike System.Windows.Automation it can time out a call into an app that hangs.
// Use and dispose it on one thread that is not a UI thread.
public sealed class UiaClient : IDisposable
{
    private static readonly Guid CUIAutomation8 = new("e22ad333-b25f-460c-83d0-0581107395c9");
    private static readonly Guid AutomationWithTimeouts = new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");

    // Positions in the COM method tables of UIAutomationClient.h, after the three of IUnknown.
    private const int GetFocusedElementSlot = 8;
    private const int AddFocusHandlerSlot = 39;
    private const int RemoveFocusHandlerSlot = 40;
    private const int SetConnectionTimeoutSlot = 61;
    private const int SetTransactionTimeoutSlot = 63;
    private const int GetRuntimeIdSlot = 4;
    private const int ControlTypeSlot = 21;
    private const int WindowControlType = 50032;
    private const int PaneControlType = 50033;
    private const int IsPasswordSlot = 35;

    private readonly object _automation;
    private readonly IntPtr _pointer;
    private IntPtr _handlerPointer;

    public UiaClient(TimeSpan timeout)
    {
        // Neither is null: a class that cannot be created throws.
        var type = Type.GetTypeFromCLSID(CUIAutomation8, throwOnError: true)!;
        _automation = Activator.CreateInstance(type)!;
        IntPtr unknown = Marshal.GetIUnknownForObject(_automation);
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in AutomationWithTimeouts, out _pointer));
        }
        finally
        {
            Marshal.Release(unknown);
        }

        uint milliseconds = (uint)timeout.TotalMilliseconds;
        Marshal.ThrowExceptionForHR(Method<SetNumber>(_pointer, SetConnectionTimeoutSlot)(_pointer, milliseconds));
        Marshal.ThrowExceptionForHR(Method<SetNumber>(_pointer, SetTransactionTimeoutSlot)(_pointer, milliseconds));
    }

    // Nothing else about the element is read: its value or its name could hold the secret.
    public bool TryReadFocused(out bool isPassword, out string? identity)
    {
        isPassword = false;
        identity = null;
        int result = Method<GetPointer>(_pointer, GetFocusedElementSlot)(_pointer, out IntPtr element);
        if ((result < 0) || (element == IntPtr.Zero))
        {
            return false;
        }

        try
        {
            if (Method<GetNumber>(element, IsPasswordSlot)(element, out int password) < 0)
            {
                return false;
            }

            isPassword = password != 0;
            // A window or pane is the app not having said which field has focus: a browser answers this
            // about its whole page until it has built its accessibility tree.
            if (!isPassword
                && ((Method<GetNumber>(element, ControlTypeSlot)(element, out int controlType) < 0)
                    || (controlType is WindowControlType or PaneControlType)))
            {
                return false;
            }
            if ((Method<GetNumbers>(element, GetRuntimeIdSlot)(element, out int[]? id) >= 0) && (id != null))
            {
                identity = string.Join('.', id);
            }

            return true;
        }
        finally
        {
            Marshal.Release(element);
        }
    }

    public void WatchFocus(Action moved)
    {
        _handlerPointer = Marshal.GetComInterfaceForObject<UiaFocusHandler, IUiaFocusChangedHandler>(
            new UiaFocusHandler(moved));
        Marshal.ThrowExceptionForHR(
            Method<AddHandler>(_pointer, AddFocusHandlerSlot)(_pointer, IntPtr.Zero, _handlerPointer));
    }

    public void Dispose()
    {
        if (_handlerPointer != IntPtr.Zero)
        {
            Method<RemoveHandler>(_pointer, RemoveFocusHandlerSlot)(_pointer, _handlerPointer);
            Marshal.Release(_handlerPointer);
            _handlerPointer = IntPtr.Zero;
        }

        Marshal.Release(_pointer);
        Marshal.ReleaseComObject(_automation);
    }

    private static T Method<T>(IntPtr instance, int slot)
    {
        IntPtr table = Marshal.ReadIntPtr(instance);
        return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(table, slot * IntPtr.Size));
    }

    private delegate int SetNumber(IntPtr self, uint value);

    private delegate int GetNumber(IntPtr self, out int value);

    private delegate int GetPointer(IntPtr self, out IntPtr value);

    private delegate int GetNumbers(
        IntPtr self, [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] out int[]? value);

    private delegate int AddHandler(IntPtr self, IntPtr cacheRequest, IntPtr handler);

    private delegate int RemoveHandler(IntPtr self, IntPtr handler);
}
