using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MbrBitEditor
{
    public sealed class PhysicalDriveInfo
    {
        public int DriveNumber { get; set; }
        public string DevicePath { get; set; }
        public string Model { get; set; }
        public string BusType { get; set; }
        public long DiskSizeBytes { get; set; }
        public uint BytesPerSector { get; set; }
        public bool IsRemovable { get; set; }
        public bool IsSystemDrive { get; set; }

        public string FormattedSize
        {
            get
            {
                if (DiskSizeBytes <= 0) return "Bilinmiyor";
                double gb = DiskSizeBytes / 1073741824.0;
                if (gb >= 1024.0)
                {
                    return string.Format("{0:0.00} TB", gb / 1024.0);
                }
                return string.Format("{0:0.0} GB", gb);
            }
        }

        public override string ToString()
        {
            string sysTag = IsSystemDrive ? " [SİSTEM DİSKİ]" : (IsRemovable ? " [ÇIKARILABİLİR]" : string.Empty);
            string modelText = string.IsNullOrEmpty(Model) ? "Fiziksel Disk" : Model;
            return string.Format("Disk {0} ({1}) — {2} | {3} | {4} B/sektör{5}",
                DriveNumber, DevicePath, modelText, FormattedSize, BytesPerSector, sysTag);
        }
    }

    public sealed class WriteMbrResult
    {
        public string BackupFilePath { get; set; }
        public bool Verified { get; set; }
        public int BytesWritten { get; set; }
        public bool VolumesLocked { get; set; }
    }

    public static class NativeDisk
    {
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_NO_BUFFERING = 0x20000000;
        private const uint FILE_FLAG_WRITE_THROUGH = 0x80000000;

        private const uint IOCTL_DISK_GET_DRIVE_GEOMETRY_EX = 0x000700A0;
        private const uint IOCTL_STORAGE_GET_DEVICE_NUMBER = 0x002D1080;
        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const uint IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS = 0x00560000;
        private const uint FSCTL_LOCK_VOLUME = 0x00090018;
        private const uint FSCTL_UNLOCK_VOLUME = 0x0009001C;
        private const uint FSCTL_DISMOUNT_VOLUME = 0x00090020;

        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_READWRITE = 0x04;

        private const uint FILE_BEGIN = 0;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(
            SafeFileHandle hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(
            SafeFileHandle hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFilePointerEx(
            SafeFileHandle hFile,
            long liDistanceToMove,
            out long lpNewFilePointer,
            uint dwMoveMethod);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushFileBuffers(SafeFileHandle hFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            SafeFileHandle hDevice,
            uint dwIoControlCode,
            byte[] lpInBuffer,
            uint nInBufferSize,
            byte[] lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint flAllocationType,
            uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFree(
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint dwFreeType);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstVolumeW(StringBuilder lpszVolumeName, uint cchBufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool FindNextVolumeW(IntPtr hFindVolume, StringBuilder lpszVolumeName, uint cchBufferLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FindVolumeClose(IntPtr hFindVolume);

        public static bool IsRunningAsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                if (identity == null) return false;
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static int GetSystemPhysicalDriveNumber()
        {
            try
            {
                string sysDrive = Environment.GetEnvironmentVariable("SystemDrive");
                if (string.IsNullOrEmpty(sysDrive))
                {
                    sysDrive = "C:";
                }
                string volumePath = @"\\.\" + sysDrive.TrimEnd('\\');
                using (SafeFileHandle handle = CreateFileW(
                    volumePath,
                    0,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    0,
                    IntPtr.Zero))
                {
                    if (handle.IsInvalid)
                    {
                        return -1;
                    }
                    byte[] outBuf = new byte[12];
                    uint returned;
                    if (DeviceIoControl(handle, IOCTL_STORAGE_GET_DEVICE_NUMBER, null, 0, outBuf, (uint)outBuf.Length, out returned, IntPtr.Zero)
                        && returned >= 8)
                    {
                        return BitConverter.ToInt32(outBuf, 4);
                    }
                }
            }
            catch
            {
                // Ignore detection failures
            }
            return -1;
        }

        public static List<PhysicalDriveInfo> EnumeratePhysicalDrives()
        {
            List<PhysicalDriveInfo> drives = new List<PhysicalDriveInfo>();
            int systemDriveNumber = GetSystemPhysicalDriveNumber();

            for (int i = 0; i < 16; i++)
            {
                string devicePath = string.Format(@"\\.\PhysicalDrive{0}", i);
                using (SafeFileHandle handle = CreateFileW(
                    devicePath,
                    GENERIC_READ,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    0,
                    IntPtr.Zero))
                {
                    if (handle.IsInvalid)
                    {
                        // Retry with 0 access just in case non-admin wants to see drive list
                        using (SafeFileHandle metaHandle = CreateFileW(
                            devicePath,
                            0,
                            FILE_SHARE_READ | FILE_SHARE_WRITE,
                            IntPtr.Zero,
                            OPEN_EXISTING,
                            0,
                            IntPtr.Zero))
                        {
                            if (metaHandle.IsInvalid)
                            {
                                continue;
                            }
                            PhysicalDriveInfo info = QueryDriveInfo(metaHandle, i, devicePath, systemDriveNumber);
                            drives.Add(info);
                        }
                        continue;
                    }

                    PhysicalDriveInfo driveInfo = QueryDriveInfo(handle, i, devicePath, systemDriveNumber);
                    drives.Add(driveInfo);
                }
            }

            return drives;
        }

        private static PhysicalDriveInfo QueryDriveInfo(SafeFileHandle handle, int driveNumber, string devicePath, int systemDriveNumber)
        {
            PhysicalDriveInfo info = new PhysicalDriveInfo
            {
                DriveNumber = driveNumber,
                DevicePath = devicePath,
                Model = "Fiziksel Disk",
                BusType = "Bilinmiyor",
                BytesPerSector = 512,
                DiskSizeBytes = 0,
                IsRemovable = false,
                IsSystemDrive = (driveNumber == systemDriveNumber)
            };

            // 1) Geometry & total size
            byte[] geomOut = new byte[256];
            uint returned;
            if (DeviceIoControl(handle, IOCTL_DISK_GET_DRIVE_GEOMETRY_EX, null, 0, geomOut, (uint)geomOut.Length, out returned, IntPtr.Zero)
                && returned >= 32)
            {
                uint bps = BitConverter.ToUInt32(geomOut, 20);
                long diskSize = BitConverter.ToInt64(geomOut, 24);
                if (bps >= 512 && bps <= 65536)
                {
                    info.BytesPerSector = bps;
                }
                if (diskSize > 0)
                {
                    info.DiskSizeBytes = diskSize;
                }
            }

            // 2) Storage device descriptor (Vendor, Product, Removable, BusType)
            byte[] queryIn = new byte[12]; // PropertyId=0 (StorageDeviceProperty), QueryType=0 (PropertyStandardQuery)
            byte[] descOut = new byte[1024];
            if (DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, queryIn, (uint)queryIn.Length, descOut, (uint)descOut.Length, out returned, IntPtr.Zero)
                && returned >= 36)
            {
                info.IsRemovable = descOut[10] != 0;
                uint vendorOffset = BitConverter.ToUInt32(descOut, 12);
                uint productOffset = BitConverter.ToUInt32(descOut, 16);
                uint busType = BitConverter.ToUInt32(descOut, 28);

                string vendor = ReadAsciiZ(descOut, vendorOffset, (int)returned).Trim();
                string product = ReadAsciiZ(descOut, productOffset, (int)returned).Trim();
                string combined = (vendor + " " + product).Trim();
                if (!string.IsNullOrEmpty(combined))
                {
                    info.Model = combined;
                }
                info.BusType = GetBusTypeName(busType);
            }

            return info;
        }

        public static byte[] ReadMbr(int driveNumber, uint sectorSize)
        {
            uint ioSize = NormalizeSectorSize(sectorSize);
            string devicePath = string.Format(@"\\.\PhysicalDrive{0}", driveNumber);

            using (SafeFileHandle handle = CreateFileW(
                devicePath,
                GENERIC_READ,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_NO_BUFFERING,
                IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Win32Exception(err, BuildAccessErrorMessage(devicePath, err, false));
                }

                byte[] sector = ReadAlignedSector0(handle, ioSize);
                byte[] mbr = new byte[MbrDocument.MbrSize];
                Array.Copy(sector, 0, mbr, 0, MbrDocument.MbrSize);
                return mbr;
            }
        }

        public static WriteMbrResult WriteMbr(int driveNumber, uint sectorSize, byte[] newMbr512, bool lockNonSystemVolumes, string backupDirectory)
        {
            if (newMbr512 == null || newMbr512.Length != MbrDocument.MbrSize)
            {
                throw new ArgumentException("MBR verisi tam olarak 512 bayt olmalıdır.", "newMbr512");
            }

            uint ioSize = NormalizeSectorSize(sectorSize);
            string devicePath = string.Format(@"\\.\PhysicalDrive{0}", driveNumber);

            // Step 1: Read current sector 0 and save mandatory automatic backup BEFORE opening for write
            byte[] currentFullSector;
            using (SafeFileHandle readHandle = CreateFileW(
                devicePath,
                GENERIC_READ,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_NO_BUFFERING,
                IntPtr.Zero))
            {
                if (readHandle.IsInvalid)
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Win32Exception(err, BuildAccessErrorMessage(devicePath, err, false));
                }
                currentFullSector = ReadAlignedSector0(readHandle, ioSize);
            }

            string backupPath = SaveAutomaticBackup(driveNumber, currentFullSector, backupDirectory);

            // Step 2: Prepare sector buffer (preserving bytes 512..ioSize-1 on 4Kn disks)
            byte[] sectorToWrite = new byte[ioSize];
            Array.Copy(currentFullSector, 0, sectorToWrite, 0, (int)ioSize);
            Array.Copy(newMbr512, 0, sectorToWrite, 0, MbrDocument.MbrSize);

            List<SafeFileHandle> lockedVolumes = new List<SafeFileHandle>();
            try
            {
                bool volumesLocked = false;
                if (lockNonSystemVolumes && driveNumber != GetSystemPhysicalDriveNumber())
                {
                    lockedVolumes = LockAndDismountVolumesOnDisk(driveNumber);
                    volumesLocked = lockedVolumes.Count > 0;
                }

                // Step 3: Write directly to sector 0 with NO_BUFFERING + WRITE_THROUGH
                using (SafeFileHandle writeHandle = CreateFileW(
                    devicePath,
                    GENERIC_READ | GENERIC_WRITE,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_NO_BUFFERING | FILE_FLAG_WRITE_THROUGH,
                    IntPtr.Zero))
                {
                    if (writeHandle.IsInvalid)
                    {
                        int err = Marshal.GetLastWin32Error();
                        throw new Win32Exception(err, BuildAccessErrorMessage(devicePath, err, true));
                    }

                    uint written = WriteAlignedSector0(writeHandle, sectorToWrite, ioSize);
                    FlushFileBuffers(writeHandle);

                    // Step 4: Read back and verify all 512 bytes
                    byte[] verifySector = ReadAlignedSector0(writeHandle, ioSize);
                    bool match = true;
                    for (int i = 0; i < MbrDocument.MbrSize; i++)
                    {
                        if (verifySector[i] != newMbr512[i])
                        {
                            match = false;
                            break;
                        }
                    }

                    return new WriteMbrResult
                    {
                        BackupFilePath = backupPath,
                        Verified = match,
                        BytesWritten = (int)written,
                        VolumesLocked = volumesLocked
                    };
                }
            }
            finally
            {
                for (int i = 0; i < lockedVolumes.Count; i++)
                {
                    SafeFileHandle vh = lockedVolumes[i];
                    if (vh != null && !vh.IsInvalid && !vh.IsClosed)
                    {
                        uint ignored;
                        DeviceIoControl(vh, FSCTL_UNLOCK_VOLUME, null, 0, null, 0, out ignored, IntPtr.Zero);
                        vh.Dispose();
                    }
                }
            }
        }

        public static string BuildBackupFilePath(int driveNumber, string preferredDirectory)
        {
            string dir = preferredDirectory;
            if (string.IsNullOrEmpty(dir))
            {
                dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups");
            }
            string fileName = string.Format("MBR_PhysicalDrive{0}_{1}.bin",
                driveNumber,
                DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            return Path.Combine(dir, fileName);
        }

        private static string SaveAutomaticBackup(int driveNumber, byte[] currentFullSector, string preferredDirectory)
        {
            string targetDir = preferredDirectory;
            if (string.IsNullOrEmpty(targetDir))
            {
                targetDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups");
            }

            try
            {
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }
            }
            catch
            {
                targetDir = Path.Combine(Path.GetTempPath(), "MbrBitEditor_Backups");
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }
            }

            string path = BuildBackupFilePath(driveNumber, targetDir);
            byte[] mbr512 = new byte[MbrDocument.MbrSize];
            Array.Copy(currentFullSector, 0, mbr512, 0, MbrDocument.MbrSize);
            File.WriteAllBytes(path, mbr512);

            FileInfo fi = new FileInfo(path);
            if (!fi.Exists || fi.Length != MbrDocument.MbrSize)
            {
                throw new IOException("Otomatik MBR yedeği doğrulanamadı. Yazma işlemi güvenlik nedeniyle iptal edildi.");
            }
            return path;
        }

        private static byte[] ReadAlignedSector0(SafeFileHandle handle, uint ioSize)
        {
            long newPos;
            if (!SetFilePointerEx(handle, 0, out newPos, FILE_BEGIN))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Disk başlangıcına (sektör 0) konumlanılamadı.");
            }

            IntPtr alignedBuf = VirtualAlloc(IntPtr.Zero, (UIntPtr)ioSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            if (alignedBuf == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Hizalı bellek (VirtualAlloc) ayrılamadı.");
            }

            try
            {
                uint bytesRead;
                if (!ReadFile(handle, alignedBuf, ioSize, out bytesRead, IntPtr.Zero))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Win32Exception(err, string.Format("Sektör 0 okunamadı (Win32 Hata Kodu: {0}).", err));
                }
                if (bytesRead < MbrDocument.MbrSize)
                {
                    throw new IOException(string.Format("Eksik sektör okundu: {0} bayt (beklenen en az 512 bayt).", bytesRead));
                }

                byte[] result = new byte[ioSize];
                Marshal.Copy(alignedBuf, result, 0, (int)ioSize);
                return result;
            }
            finally
            {
                VirtualFree(alignedBuf, UIntPtr.Zero, MEM_RELEASE);
            }
        }

        private static uint WriteAlignedSector0(SafeFileHandle handle, byte[] data, uint ioSize)
        {
            long newPos;
            if (!SetFilePointerEx(handle, 0, out newPos, FILE_BEGIN))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Disk başlangıcına (sektör 0) konumlanılamadı.");
            }

            IntPtr alignedBuf = VirtualAlloc(IntPtr.Zero, (UIntPtr)ioSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            if (alignedBuf == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Hizalı bellek (VirtualAlloc) ayrılamadı.");
            }

            try
            {
                Marshal.Copy(data, 0, alignedBuf, (int)ioSize);
                uint bytesWritten;
                if (!WriteFile(handle, alignedBuf, ioSize, out bytesWritten, IntPtr.Zero))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Win32Exception(err, BuildWriteFailureMessage(err));
                }
                if (bytesWritten < ioSize)
                {
                    throw new IOException(string.Format("Eksik yazma gerçekleşti: {0}/{1} bayt.", bytesWritten, ioSize));
                }
                return bytesWritten;
            }
            finally
            {
                VirtualFree(alignedBuf, UIntPtr.Zero, MEM_RELEASE);
            }
        }

        private static List<SafeFileHandle> LockAndDismountVolumesOnDisk(int targetDriveNumber)
        {
            List<SafeFileHandle> locked = new List<SafeFileHandle>();
            StringBuilder volName = new StringBuilder(260);
            IntPtr findHandle = FindFirstVolumeW(volName, (uint)volName.Capacity);
            if (findHandle == IntPtr.Zero || findHandle == new IntPtr(-1))
            {
                return locked;
            }

            try
            {
                do
                {
                    string path = volName.ToString().TrimEnd('\\');
                    if (VolumeBelongsToDisk(path, targetDriveNumber))
                    {
                        SafeFileHandle vh = CreateFileW(
                            path,
                            GENERIC_READ | GENERIC_WRITE,
                            FILE_SHARE_READ | FILE_SHARE_WRITE,
                            IntPtr.Zero,
                            OPEN_EXISTING,
                            0,
                            IntPtr.Zero);
                        if (!vh.IsInvalid)
                        {
                            uint returned;
                            bool isLocked = DeviceIoControl(vh, FSCTL_LOCK_VOLUME, null, 0, null, 0, out returned, IntPtr.Zero);
                            if (isLocked)
                            {
                                DeviceIoControl(vh, FSCTL_DISMOUNT_VOLUME, null, 0, null, 0, out returned, IntPtr.Zero);
                                locked.Add(vh);
                            }
                            else
                            {
                                vh.Dispose();
                            }
                        }
                    }
                    volName.Length = 0;
                    volName.Capacity = 260;
                }
                while (FindNextVolumeW(findHandle, volName, (uint)volName.Capacity));
            }
            finally
            {
                FindVolumeClose(findHandle);
            }

            return locked;
        }

        private static bool VolumeBelongsToDisk(string volumePathNoTrailingSlash, int targetDriveNumber)
        {
            using (SafeFileHandle vh = CreateFileW(
                volumePathNoTrailingSlash,
                0,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                0,
                IntPtr.Zero))
            {
                if (vh.IsInvalid) return false;
                byte[] outBuf = new byte[256];
                uint returned;
                if (!DeviceIoControl(vh, IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS, null, 0, outBuf, (uint)outBuf.Length, out returned, IntPtr.Zero))
                {
                    return false;
                }
                if (returned < 12) return false;

                uint extentCount = BitConverter.ToUInt32(outBuf, 0);
                // VOLUME_DISK_EXTENTS: DWORD NumberOfDiskExtents (0..3), 4 bytes padding on 8-byte alignment, then DISK_EXTENT[0] at offset 8
                // Each DISK_EXTENT is 24 bytes: DWORD DiskNumber (0..3), 4 bytes pad, LARGE_INTEGER StartingOffset (8..15), LARGE_INTEGER ExtentLength (16..23)
                for (uint i = 0; i < extentCount; i++)
                {
                    int offset = 8 + (int)(i * 24);
                    if (offset + 4 <= returned)
                    {
                        int diskNum = BitConverter.ToInt32(outBuf, offset);
                        if (diskNum == targetDriveNumber)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static uint NormalizeSectorSize(uint sectorSize)
        {
            if (sectorSize < 512) return 512;
            if (sectorSize > 65536) return 4096;
            if ((sectorSize % 512) != 0) return 512;
            return sectorSize;
        }

        private static string ReadAsciiZ(byte[] buffer, uint offset, int validLength)
        {
            if (offset == 0 || offset >= validLength) return string.Empty;
            int end = (int)offset;
            while (end < validLength && buffer[end] != 0)
            {
                end++;
            }
            if (end <= offset) return string.Empty;
            return Encoding.ASCII.GetString(buffer, (int)offset, end - (int)offset);
        }

        private static string GetBusTypeName(uint busType)
        {
            switch (busType)
            {
                case 1: return "SCSI";
                case 2: return "ATAPI";
                case 3: return "ATA";
                case 7: return "USB";
                case 8: return "RAID";
                case 10: return "SAS";
                case 11: return "SATA";
                case 12: return "SD";
                case 13: return "MMC";
                case 14: return "Virtual";
                case 17: return "NVMe";
                default: return "Diğer";
            }
        }

        private static string BuildAccessErrorMessage(string devicePath, int win32Error, bool forWrite)
        {
            string mode = forWrite ? "yazma" : "okuma";
            if (win32Error == 5)
            {
                return string.Format("{0} için {1} erişimi reddedildi (Hata 5 - ERROR_ACCESS_DENIED).\r\n" +
                    "Programın Yönetici (Administrator) olarak çalıştığından ve bir güvenlik/antivirüs yazılımının ham disk yazımını engellemediğinden emin olun.",
                    devicePath, mode);
            }
            if (win32Error == 2)
            {
                return string.Format("{0} bulunamadı (Hata 2). Disk çıkarılmış olabilir.", devicePath);
            }
            return string.Format("{0} açılamadı (Win32 Hata Kodu: {1}).", devicePath, win32Error);
        }

        private static string BuildWriteFailureMessage(int win32Error)
        {
            if (win32Error == 5)
            {
                return "Sektör 0 yazımı reddedildi (Hata 5 - ERROR_ACCESS_DENIED).\r\n" +
                    "Olası nedenler:\r\n" +
                    "- Diskte bağlı bir birim sektör 0 ile çakışıyor olabilir (harici/USB disk ise 'Birimleri kilitle ve ayır' seçeneğini işaretleyin).\r\n" +
                    "- Antivirüs veya Windows koruma yazılımı MBR yazımını engelliyor olabilir.";
            }
            if (win32Error == 19)
            {
                return "Disk yazma korumalı (Hata 19 - ERROR_WRITE_PROTECT).";
            }
            return string.Format("Sektör 0 diske yazılamadı (Win32 Hata Kodu: {0}).", win32Error);
        }
    }
}
