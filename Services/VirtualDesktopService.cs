using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace OmarchyBar.Services
{
    public class WorkspaceInfo
    {
        public int Index { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public bool HasWindows { get; set; }
    }

    /// <summary>
    /// Integrates directly with Windows 11 Virtual Desktops (Win+Tab).
    /// Supports Win11 24H2/23H2 (Build 22631.3085+ & 26100+), older Win11 22H2/23H2,
    /// and includes a graceful registry + shortcut fallback.
    /// </summary>
    public class VirtualDesktopService
    {
        private static readonly Guid CLSID_ImmersiveShell = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
        private static readonly Guid CLSID_VirtualDesktopManagerInternal = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
        private static readonly Guid CLSID_VirtualDesktopManager = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");

        private static readonly Guid IID_IVirtualDesktop24H2 = new Guid("3F07F4BE-B107-441A-AF0F-39D82529072C");

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
        private interface IServiceProvider10
        {
            [return: MarshalAs(UnmanagedType.IUnknown)]
            object QueryService(ref Guid service, ref Guid riid);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
        private interface IObjectArray
        {
            void GetCount(out int count);
            void GetAt(int index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object obj);
        }

        // Public documented Windows Virtual Desktop Manager
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B")]
        private interface IVirtualDesktopManagerPublic
        {
            bool IsWindowOnCurrentVirtualDesktop(IntPtr topLevelWindow);
            Guid GetWindowDesktopId(IntPtr topLevelWindow);
            void MoveWindowToDesktop(IntPtr topLevelWindow, ref Guid desktopId);
        }

        // Windows 11 23H2/24H2 IVirtualDesktop
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("3F07F4BE-B107-441A-AF0F-39D82529072C")]
        private interface IVirtualDesktop24H2
        {
            bool IsViewVisible(IntPtr view);
            Guid GetId();
            IntPtr GetName();
            IntPtr GetWallpaperPath();
            bool IsRemote();
        }

        // Windows 11 23H2/24H2 (22631.3085+ and 26100+) IVirtualDesktopManagerInternal
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("53F5CA0B-158F-4124-900C-057158060B27")]
        private interface IVirtualDesktopManagerInternal24H2
        {
            int GetCount();
            void MoveViewToDesktop(IntPtr view, IVirtualDesktop24H2 desktop);
            bool CanViewMoveDesktops(IntPtr view);
            IVirtualDesktop24H2 GetCurrentDesktop();
            void GetDesktops(out IObjectArray desktops);
            [PreserveSig]
            int GetAdjacentDesktop(IVirtualDesktop24H2 from, int direction, out IVirtualDesktop24H2 desktop);
            void SwitchDesktop(IVirtualDesktop24H2 desktop);
        }

        // Windows 11 22H2 / early 23H2 IVirtualDesktopManagerInternal
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("A3175A2D-ED71-4090-9F53-0D72C8D825D8")]
        private interface IVirtualDesktopManagerInternal23H2
        {
            int GetCount();
            void MoveViewToDesktop(IntPtr view, IVirtualDesktop24H2 desktop);
            bool CanViewMoveDesktops(IntPtr view);
            IVirtualDesktop24H2 GetCurrentDesktop();
            void GetDesktops(out IObjectArray desktops);
            [PreserveSig]
            int GetAdjacentDesktop(IVirtualDesktop24H2 from, int direction, out IVirtualDesktop24H2 desktop);
            void SwitchDesktop(IVirtualDesktop24H2 desktop);
        }

        private IVirtualDesktopManagerInternal24H2 _mgr24H2;
        private IVirtualDesktopManagerInternal23H2 _mgr23H2;
        private IVirtualDesktopManagerPublic _publicMgr;
        private bool _comInitialized;
        private int _lastKnownCount = 1;
        private int _lastKnownActiveIndex = 0;
        private HashSet<Guid> _cachedOccupied = new HashSet<Guid>();
        private DateTime _lastOccupiedCheck = DateTime.MinValue;

        public bool IsComAvailable { get { return _mgr24H2 != null || _mgr23H2 != null; } }

        public VirtualDesktopService()
        {
            TryInitializeCom();
        }

        private void TryInitializeCom()
        {
            if (_comInitialized) return;
            _comInitialized = true;

            try
            {
                var pubType = Type.GetTypeFromCLSID(CLSID_VirtualDesktopManager);
                if (pubType != null)
                {
                    _publicMgr = Activator.CreateInstance(pubType) as IVirtualDesktopManagerPublic;
                }
            }
            catch { }

            try
            {
                var shellType = Type.GetTypeFromCLSID(CLSID_ImmersiveShell);
                if (shellType == null) return;
                var shell = Activator.CreateInstance(shellType) as IServiceProvider10;
                if (shell == null) return;

                Guid service = CLSID_VirtualDesktopManagerInternal;

                // Try Win11 24H2 / 23H2+ IID first
                try
                {
                    Guid iid24 = typeof(IVirtualDesktopManagerInternal24H2).GUID;
                    _mgr24H2 = shell.QueryService(ref service, ref iid24) as IVirtualDesktopManagerInternal24H2;
                }
                catch
                {
                    _mgr24H2 = null;
                }

                // Fallback to Win11 22H2/early 23H2 IID
                if (_mgr24H2 == null)
                {
                    try
                    {
                        Guid iid23 = typeof(IVirtualDesktopManagerInternal23H2).GUID;
                        _mgr23H2 = shell.QueryService(ref service, ref iid23) as IVirtualDesktopManagerInternal23H2;
                    }
                    catch
                    {
                        _mgr23H2 = null;
                    }
                }
            }
            catch
            {
                _mgr24H2 = null;
                _mgr23H2 = null;
            }
        }

        public List<WorkspaceInfo> GetWorkspaces()
        {
            // Only scan all windows for occupied desktops every 3 seconds to keep UI-thread calls <0.2ms
            if ((DateTime.UtcNow - _lastOccupiedCheck).TotalSeconds >= 3.0)
            {
                _cachedOccupied = GetOccupiedDesktopIds();
                _lastOccupiedCheck = DateTime.UtcNow;
            }
            var occupiedDesktops = _cachedOccupied;

            if (_mgr24H2 != null)
            {
                try
                {
                    return ReadFromCom24H2(occupiedDesktops);
                }
                catch
                {
                    // Explorer may have restarted; retry COM initialization next tick
                    _mgr24H2 = null;
                    _comInitialized = false;
                }
            }
            else if (_mgr23H2 != null)
            {
                try
                {
                    return ReadFromCom23H2(occupiedDesktops);
                }
                catch
                {
                    _mgr23H2 = null;
                    _comInitialized = false;
                }
            }
            else
            {
                // Retry once in case Explorer restarted
                TryInitializeCom();
            }

            return ReadFromRegistryFallback(occupiedDesktops);
        }

        private List<WorkspaceInfo> ReadFromCom24H2(HashSet<Guid> occupiedDesktops)
        {
            var result = new List<WorkspaceInfo>();
            var current = _mgr24H2.GetCurrentDesktop();
            Guid currentId = current != null ? current.GetId() : Guid.Empty;

            IObjectArray arr;
            _mgr24H2.GetDesktops(out arr);
            if (arr == null) return result;

            try
            {
                int count;
                arr.GetCount(out count);
                Guid iid = IID_IVirtualDesktop24H2;

                for (int i = 0; i < count; i++)
                {
                    object obj;
                    arr.GetAt(i, ref iid, out obj);
                    var vd = obj as IVirtualDesktop24H2;
                    if (vd == null) continue;

                    Guid id = vd.GetId();
                    string name = string.Empty;
                    try { name = NativeMethods.HStringToString(vd.GetName()); } catch { }
                    if (string.IsNullOrWhiteSpace(name)) name = "Escritorio " + (i + 1);

                    bool isActive = id == currentId;
                    if (isActive) _lastKnownActiveIndex = i;

                    result.Add(new WorkspaceInfo
                    {
                        Index = i,
                        Id = id,
                        Name = name,
                        IsActive = isActive,
                        HasWindows = isActive || occupiedDesktops.Contains(id)
                    });
                }
                _lastKnownCount = result.Count;
            }
            finally
            {
                Marshal.ReleaseComObject(arr);
            }

            return result;
        }

        private List<WorkspaceInfo> ReadFromCom23H2(HashSet<Guid> occupiedDesktops)
        {
            var result = new List<WorkspaceInfo>();
            var current = _mgr23H2.GetCurrentDesktop();
            Guid currentId = current != null ? current.GetId() : Guid.Empty;

            IObjectArray arr;
            _mgr23H2.GetDesktops(out arr);
            if (arr == null) return result;

            try
            {
                int count;
                arr.GetCount(out count);
                Guid iid = IID_IVirtualDesktop24H2;

                for (int i = 0; i < count; i++)
                {
                    object obj;
                    arr.GetAt(i, ref iid, out obj);
                    var vd = obj as IVirtualDesktop24H2;
                    if (vd == null) continue;

                    Guid id = vd.GetId();
                    string name = string.Empty;
                    try { name = NativeMethods.HStringToString(vd.GetName()); } catch { }
                    if (string.IsNullOrWhiteSpace(name)) name = "Escritorio " + (i + 1);

                    bool isActive = id == currentId;
                    if (isActive) _lastKnownActiveIndex = i;

                    result.Add(new WorkspaceInfo
                    {
                        Index = i,
                        Id = id,
                        Name = name,
                        IsActive = isActive,
                        HasWindows = isActive || occupiedDesktops.Contains(id)
                    });
                }
                _lastKnownCount = result.Count;
            }
            finally
            {
                Marshal.ReleaseComObject(arr);
            }

            return result;
        }

        private List<WorkspaceInfo> ReadFromRegistryFallback(HashSet<Guid> occupiedDesktops)
        {
            var result = new List<WorkspaceInfo>();
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops"))
                {
                    if (key != null)
                    {
                        byte[] idsBytes = key.GetValue("VirtualDesktopIDs") as byte[];
                        byte[] curBytes = key.GetValue("CurrentVirtualDesktop") as byte[];
                        Guid curId = (curBytes != null && curBytes.Length == 16) ? new Guid(curBytes) : Guid.Empty;

                        if (idsBytes != null && idsBytes.Length >= 16)
                        {
                            int count = idsBytes.Length / 16;
                            for (int i = 0; i < count; i++)
                            {
                                byte[] slice = new byte[16];
                                Array.Copy(idsBytes, i * 16, slice, 0, 16);
                                Guid id = new Guid(slice);
                                string name = ReadDesktopNameFromRegistry(key, id);
                                if (string.IsNullOrWhiteSpace(name)) name = "Escritorio " + (i + 1);

                                bool isActive = (curId != Guid.Empty && id == curId) || (curId == Guid.Empty && i == _lastKnownActiveIndex);
                                if (isActive) _lastKnownActiveIndex = i;

                                result.Add(new WorkspaceInfo
                                {
                                    Index = i,
                                    Id = id,
                                    Name = name,
                                    IsActive = isActive,
                                    HasWindows = isActive || occupiedDesktops.Contains(id)
                                });
                            }
                            _lastKnownCount = result.Count;
                            return result;
                        }
                    }
                }
            }
            catch { }

            // Single default workspace fallback
            result.Add(new WorkspaceInfo
            {
                Index = 0,
                Id = Guid.Empty,
                Name = "Escritorio 1",
                IsActive = true,
                HasWindows = true
            });
            _lastKnownCount = 1;
            _lastKnownActiveIndex = 0;
            return result;
        }

        private string ReadDesktopNameFromRegistry(RegistryKey root, Guid id)
        {
            try
            {
                using (var sub = root.OpenSubKey(@"Desktops\{" + id.ToString().ToUpperInvariant() + "}"))
                {
                    return sub != null ? sub.GetValue("Name") as string : null;
                }
            }
            catch
            {
                return null;
            }
        }

        private HashSet<Guid> GetOccupiedDesktopIds()
        {
            var occupied = new HashSet<Guid>();
            if (_publicMgr == null) return occupied;

            try
            {
                NativeMethods.EnumWindows((hwnd, lParam) =>
                {
                    if (!NativeMethods.IsWindowVisible(hwnd)) return true;
                    int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                    if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;
                    if (NativeMethods.GetWindowTextLength(hwnd) == 0) return true;

                    try
                    {
                        Guid desktopId = _publicMgr.GetWindowDesktopId(hwnd);
                        if (desktopId != Guid.Empty)
                        {
                            occupied.Add(desktopId);
                        }
                    }
                    catch { }

                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            return occupied;
        }

        public void SwitchToDesktop(int targetIndex)
        {
            if (targetIndex < 0) return;

            if (_mgr24H2 != null)
            {
                try
                {
                    IObjectArray arr;
                    _mgr24H2.GetDesktops(out arr);
                    if (arr != null)
                    {
                        try
                        {
                            int count;
                            arr.GetCount(out count);
                            if (targetIndex < count)
                            {
                                Guid iid = IID_IVirtualDesktop24H2;
                                object obj;
                                arr.GetAt(targetIndex, ref iid, out obj);
                                var vd = obj as IVirtualDesktop24H2;
                                if (vd != null)
                                {
                                    _mgr24H2.SwitchDesktop(vd);
                                    _lastKnownActiveIndex = targetIndex;
                                    return;
                                }
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(arr);
                        }
                    }
                }
                catch { }
            }
            else if (_mgr23H2 != null)
            {
                try
                {
                    IObjectArray arr;
                    _mgr23H2.GetDesktops(out arr);
                    if (arr != null)
                    {
                        try
                        {
                            int count;
                            arr.GetCount(out count);
                            if (targetIndex < count)
                            {
                                Guid iid = IID_IVirtualDesktop24H2;
                                object obj;
                                arr.GetAt(targetIndex, ref iid, out obj);
                                var vd = obj as IVirtualDesktop24H2;
                                if (vd != null)
                                {
                                    _mgr23H2.SwitchDesktop(vd);
                                    _lastKnownActiveIndex = targetIndex;
                                    return;
                                }
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(arr);
                        }
                    }
                }
                catch { }
            }

            // Fallback using native Win+Ctrl+Left/Right shortcuts
            int delta = targetIndex - _lastKnownActiveIndex;
            if (delta == 0) return;

            int steps = Math.Abs(delta);
            bool goRight = delta > 0;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                for (int i = 0; i < steps; i++)
                {
                    if (goRight) NativeMethods.SwitchDesktopRightShortcut();
                    else NativeMethods.SwitchDesktopLeftShortcut();
                    Thread.Sleep(60);
                }
            });
            _lastKnownActiveIndex = targetIndex;
        }

        public void SwitchAdjacent(int delta)
        {
            if (delta == 0) return;
            int target = _lastKnownActiveIndex + (delta > 0 ? 1 : -1);
            if (target < 0 || target >= _lastKnownCount) return;
            SwitchToDesktop(target);
        }

        public void CreateNewDesktop()
        {
            NativeMethods.CreateDesktopShortcut();
        }

        public void CloseCurrentDesktop()
        {
            if (_lastKnownCount <= 1) return;
            NativeMethods.CloseDesktopShortcut();
        }
    }
}
