using System.Runtime.InteropServices;

namespace DriverAssistant;

internal static class CatalogTrust
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FileSubject
    {
        public uint Size;
        public nint Path, Handle, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustRequest
    {
        public uint Size;
        public nint Policy, Client;
        public uint Ui, Revocation, SubjectType;
        public nint File;
        public uint StateAction;
        public nint State, Url;
        public uint Flags, Context;
        public nint SignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(nint window, ref Guid policy, ref TrustRequest request);

    public static bool Verify(string path)
    {
        if (!File.Exists(path)) return false;
        var policy = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var request = new TrustRequest
        {
            Size = (uint)Marshal.SizeOf<TrustRequest>(),
            Ui = 2,             // No interactive trust prompts
            SubjectType = 1,    // WTD_CHOICE_FILE
            Flags = 0x80,       // Check revocation for the chain excluding the root
            Context = 1,
            StateAction = 1
        };
        var file = new FileSubject { Size = (uint)Marshal.SizeOf<FileSubject>() };
        try
        {
            file.Path = Marshal.StringToHGlobalUni(Path.GetFullPath(path));
            request.File = Marshal.AllocHGlobal((int)file.Size);
            Marshal.StructureToPtr(file, request.File, false);
            try
            {
                return WinVerifyTrust(-1, ref policy, ref request) == 0;
            }
            finally
            {
                request.StateAction = 2; // Release the provider state even on failed verification.
                WinVerifyTrust(-1, ref policy, ref request);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(request.File);
            Marshal.FreeHGlobal(file.Path);
        }
    }
}
