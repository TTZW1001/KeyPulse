namespace KeyPulse.Infrastructure.Input;

internal static class MouseInputCompatibility
{
    // Issue #1: MouseInc 2.13.4 replayed right clicks with this tag and a null device.
    // This is an observed signature, not a Windows injection flag. Other versions
    // may change it, and unrelated input with both traits is indistinguishable.
    // Never match on a null device alone: precision touchpads can report one.
    private const uint MouseIncReplayTag = 0x1603ABD9;
    private const ushort RightTransitions = RawInputNativeMethods.RI_MOUSE_RIGHT_BUTTON_DOWN |
                                            RawInputNativeMethods.RI_MOUSE_RIGHT_BUTTON_UP;

    public static ushort FilterButtonFlags(ushort flags, IntPtr device, uint extraInformation)
    {
        if (device == IntPtr.Zero && extraInformation == MouseIncReplayTag)
        {
            return (ushort)(flags & ~RightTransitions);
        }

        return flags;
    }
}
