# 落点清理 v0.12

- BleachBit (https://github.com/bleachbit/bleachbit, GPL-3.0): use the workflow of previewing before selection and explicit cleanup, with categories and exclusions (https://docs.bleachbit.org/doc/command-line-interface/index.html). No source code, CleanerML rules, bundled executable, or runtime dependency copied.
- WinDirStat (https://github.com/windirstat/windirstat): retain the boundary between disk inspection and explicit, per-disk cleanup. Its GPL code is not used.
- Czkawka (https://github.com/qarmin/czkawka, MIT): separate duplicate detection from default cleanup; do not integrate duplicate removal in this version. Bulk Crap Uninstaller (https://github.com/BCUninstaller/Bulk-Crap-Uninstaller): not used, as the primary scope is application uninstall.
- Windows Storage Sense (https://support.microsoft.com/en-us/windows/experience/storage-filemanagement/manage-drive-space-with-storage-sense): Windows retains Recycle Bin and system cleanup. Local allowlists for stale top-level user temp leaves, DirectX/NVIDIA shader cache, and Chrome/Edge Cache and Code Cache. All checkboxes off initially. Only local fixed volumes; no registry, cookies, login state, browser history, user files, downloads or creative-app caches.
- Local native executor: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-setfileinformationbyhandle ; exclusive handle, volume and resolved leaf verification, matching size/time, no links, no recursive deletion. Real data is never cleaned in tests. Logical file lengths are not physical free-space change.

## v0.13: Candidate rules
- [BleachBit Brave](https://github.com/bleachbit/bleachbit/blob/master/cleaners/brave.xml): recognized browser profiles; Cache, Code Cache, GPUCache only. Chrome/Edge also get GPUCache. No settings, network state, history, or site storage.
- [BleachBit Firefox](https://github.com/bleachbit/bleachbit/blob/master/cleaners/firefox.xml): standard local browser profile cache. Only cache2/entries, no cache index or roaming profile data.
- [Microsoft WER LocalDumps](https://learn.microsoft.com/en-us/windows/win32/wer/collecting-user-mode-dumps): independent optional diagnostic category. Only default local CrashDumps directory, top-level .dmp files at least 30 days old.
- [Winapp2](https://github.com/MoscaDotTo/Winapp2) compared for scope, not imported. No Explorer restart or registry, OS update, and Defender cleaners; Windows handles system cleanup. No live deletions.

## v0.15 · 整盘分类清理
- [WinDirStat](https://github.com/windirstat/windirstat)：借鉴整盘按类别和大文件汇总；文件级路径、位置、目录浏览只出现在二级详情。
- [BleachBit](https://github.com/bleachbit/bleachbit)：借鉴看范围、确认再执行；不复用其代码或规则文件。只有当前用户 Temp 顶层满 48 小时的受限扩展名标为「可清」；其余个人文件要逐项选择，系统及应用数据不提供直接回收。
- [Windows IFileOperation](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifileoperation-setoperationflags)：按用户确认调用回收站，系统不支持时不做自有永久删除；保留 Windows 永久操作警告，不清空回收站、不在后台清理。体积按文件逻辑字节估算，回收不等于实际可用空间已增加。