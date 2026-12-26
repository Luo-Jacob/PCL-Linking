using Microsoft.Win32;

namespace MeloongCore.Wpf;

public static class Dialogs {

    /// <summary>
    /// 弹出 “保存” 弹窗，返回用户指定的路径，若取消则返回 <c>null</c>。
    /// <para/> <paramref name="filter"/> 中的扩展名不加 <c>.</c>。
    /// </summary>
    public static string? SaveFile(string title, string defaultFileName = "", string? defaultDirectory = null, IEnumerable<(string Extension, string Display)>? filter = null) {
        var filters = filter?.ToList();
        var dialog = new SaveFileDialog {
            AddExtension = true,
            Title = title,
            FileName = defaultFileName
        };
        if (!string.IsNullOrEmpty(defaultDirectory) && DirectoryUtils.Exists(defaultDirectory!)) dialog.InitialDirectory = PathUtils.ToShortPath(defaultDirectory!);
        if (filters is not null) {
            dialog.Filter = filters.Select(f => $"{f.Display}(*.{f.Extension})|*.{f.Extension}").Join("|");
        }

        Logger.Info($"保存弹窗：{dialog.Title}（FileName={dialog.FileName}, InitialDirectory={dialog.InitialDirectory}, Filter={dialog.Filter}）");
        if (dialog.ShowDialog() != true) return null;

        var result = dialog.FileName;
        Logger.Info($"保存弹窗返回：{result}");
        if (!result.Contains(Path.DirectorySeparatorChar)) return null;
        // AddExtension 可能失效，需要手动补全（#8214）
        if (filters != null && !string.IsNullOrEmpty(result) && !filters.Any(f => result.EndsWithF("." + f.Extension, true))) {
            result += "." + filters[dialog.FilterIndex - 1].Extension;
            Logger.Warn($"选择文件的返回无扩展名，将会手动添加，修改后为：{result}");
        }
        return result;
    }

    /// <summary>
    /// 弹出 “选择文件” 弹窗，返回用户选择的文件路径，若取消则返回空数组。
    /// <para/> 若使用扩展名 <paramref name="filter"/>，则扩展名不加 <c>.</c>。
    /// </summary>
    public static List<string> SelectFile(string title, bool multiselect, string? defaultDirectory = null, OneOf<IEnumerable<(string[] Extensions, string Display)>, string>? filter = null) {
        var dialog = new OpenFileDialog {
            AddExtension = true,
            CheckFileExists = true,
            Multiselect = multiselect,
            Title = title,
            ValidateNames = true
        };
        if (!string.IsNullOrEmpty(defaultDirectory) && DirectoryUtils.Exists(defaultDirectory!)) dialog.InitialDirectory = PathUtils.ToShortPath(defaultDirectory!);
        if (filter is not null) {
            if (filter.Value.Is<string>()) {
                dialog.Filter = filter.Value.As<string>();
            } else {
                dialog.Filter = filter.Value.As<IEnumerable<(string[] Extensions, string Display)>>().Select(f => {
                    var exts = string.Join(";", f.Extensions.Select(e => $"*.{e}"));
                    return $"{f.Display}({exts})|{exts}";
                }).Join("|");
            }
        }

        Logger.Info($"选择文件弹窗：{dialog.Title}（Multiselect={dialog.Multiselect}, InitialDirectory={dialog.InitialDirectory}, Filter={dialog.Filter}）");
        if (dialog.ShowDialog() != true) return [];

        var results = dialog.FileNames.Where(f => f.Contains(Path.DirectorySeparatorChar)).ToList();
        Logger.Info($"选择文件弹窗返回：{results.Join(",")}");
        return results;
    }

    /// <summary>
    /// 弹出 “选择文件夹” 弹窗，返回用户选择的文件夹路径（以分隔符结尾），若取消则返回空数组。
    /// </summary>
    public static List<string> SelectFolder(string title, bool multiselect, string? defaultDirectory = null) {
        Logger.Info($"选择文件夹弹窗：{title}（Multiselect={multiselect}, SelectedPath={defaultDirectory}）");
        var results = NativeFolderDialog.Show(title, multiselect, defaultDirectory)
            .Where(f => f.Contains(Path.DirectorySeparatorChar))
            .Select(PathUtils.AddSlashSuffix)
            .ToList();
        Logger.Info($"选择文件夹弹窗返回：{results.Join(",")}");
        return results;
    }

    private static class NativeFolderDialog {
        private const uint FOS_PICKFOLDERS = 0x20;
        private const uint FOS_FORCEFILESYSTEM = 0x40;
        private const uint FOS_ALLOWMULTISELECT = 0x200;
        private const uint FOS_NOCHANGEDIR = 0x8;
        private const uint SIGDN_FILESYSPATH = 0x80058000;
        private const uint HRESULT_CANCELLED = 0x800704C7;

        public static List<string> Show(string title, bool multiselect, string? defaultDirectory) {
            var paths = new List<string>();
            IFileOpenDialog? dlg = null;
            IShellItem? initFolder = null;
            IShellItemArray? items = null;
            try {
                dlg = (IFileOpenDialog)new FileOpenDialogClass();
                dlg.GetOptions(out uint opts);
                opts |= FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_NOCHANGEDIR;
                if (multiselect) opts |= FOS_ALLOWMULTISELECT;
                dlg.SetOptions(opts);
                if (!string.IsNullOrEmpty(title)) dlg.SetTitle(title);

                if (!string.IsNullOrEmpty(defaultDirectory) && DirectoryUtils.Exists(defaultDirectory!)) {
                    Guid shellItemGuid = typeof(IShellItem).GUID;
                    if (SHCreateItemFromParsingName(defaultDirectory!, IntPtr.Zero, ref shellItemGuid, out initFolder) == 0 && initFolder != null) {
                        dlg.SetFolder(initFolder);
                    }
                }

                IntPtr owner = System.Windows.Application.Current?.MainWindow is System.Windows.Window win
                    ? new System.Windows.Interop.WindowInteropHelper(win).Handle
                    : IntPtr.Zero;
                int hr = dlg.Show(owner);
                if (unchecked((uint)hr) == HRESULT_CANCELLED || hr < 0) return paths;

                if (multiselect) {
                    dlg.GetResults(out items);
                    if (items != null) {
                        items.GetCount(out uint count);
                        for (uint i = 0; i < count; i++) {
                            items.GetItemAt(i, out IShellItem? item);
                            if (item != null) {
                                try {
                                    item.GetDisplayName(SIGDN_FILESYSPATH, out string p);
                                    if (!string.IsNullOrEmpty(p)) paths.Add(p);
                                } finally {
                                    Marshal.ReleaseComObject(item);
                                }
                            }
                        }
                    }
                } else {
                    dlg.GetResult(out IShellItem? item);
                    if (item != null) {
                        try {
                            item.GetDisplayName(SIGDN_FILESYSPATH, out string p);
                            if (!string.IsNullOrEmpty(p)) paths.Add(p);
                        } finally {
                            Marshal.ReleaseComObject(item);
                        }
                    }
                }
            } finally {
                if (items != null) Marshal.ReleaseComObject(items);
                if (initFolder != null) Marshal.ReleaseComObject(initFolder);
                if (dlg != null) Marshal.ReleaseComObject(dlg);
            }
            return paths;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItem? ppv);

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogClass { }

        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes();
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace();
            void SetDefaultExtension();
            void Close();
            void SetClientGuid();
            void ClearClientData();
            void SetFilter();
            void GetResults(out IShellItemArray ppenum);
            void GetSelectedItems(out IShellItemArray ppsai);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem {
            void BindToHandler();
            void GetParent();
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes();
            void Compare();
        }

        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray {
            void BindToHandler();
            void GetPropertyStore();
            void GetPropertyDescriptionList();
            void GetAttributes();
            void GetCount(out uint pdwNumItems);
            void GetItemAt(uint dwIndex, out IShellItem ppsi);
            void EnumItems();
        }
    }

}
