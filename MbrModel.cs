using System;
using System.Collections.Generic;
using System.Text;

namespace MbrBitEditor
{
    public enum MbrRegion
    {
        BootstrapCode,
        DiskSignature,
        ReservedNull,
        Partition1,
        Partition2,
        Partition3,
        Partition4,
        BootSignature
    }

    public sealed class PartitionEntry
    {
        public int Index { get; set; }
        public int Offset { get; set; }
        public byte Status { get; set; }
        public byte StartHead { get; set; }
        public int StartSector { get; set; }
        public int StartCylinder { get; set; }
        public byte PartitionType { get; set; }
        public byte EndHead { get; set; }
        public int EndSector { get; set; }
        public int EndCylinder { get; set; }
        public uint StartLba { get; set; }
        public uint SectorCount { get; set; }

        public bool IsBootable
        {
            get { return Status == 0x80; }
        }

        public bool IsEmpty
        {
            get { return PartitionType == 0x00 && StartLba == 0 && SectorCount == 0; }
        }

        public string TypeName
        {
            get { return GetPartitionTypeName(PartitionType); }
        }

        public string FormatSize(uint bytesPerSector)
        {
            if (SectorCount == 0)
            {
                return "-";
            }
            double totalBytes = (double)SectorCount * (double)(bytesPerSector > 0 ? bytesPerSector : 512);
            if (totalBytes >= 1099511627776.0)
            {
                return string.Format("{0:0.00} TiB", totalBytes / 1099511627776.0);
            }
            if (totalBytes >= 1073741824.0)
            {
                return string.Format("{0:0.00} GiB", totalBytes / 1073741824.0);
            }
            if (totalBytes >= 1048576.0)
            {
                return string.Format("{0:0.0} MiB", totalBytes / 1048576.0);
            }
            return string.Format("{0:0.0} KiB", totalBytes / 1024.0);
        }

        public static string GetPartitionTypeName(byte type)
        {
            switch (type)
            {
                case 0x00: return "Boş";
                case 0x01: return "FAT12";
                case 0x04: return "FAT16 (<32MB)";
                case 0x05: return "Extended (CHS)";
                case 0x06: return "FAT16B";
                case 0x07: return "NTFS / exFAT / HPFS";
                case 0x0B: return "FAT32 (CHS)";
                case 0x0C: return "FAT32 (LBA)";
                case 0x0E: return "FAT16B (LBA)";
                case 0x0F: return "Extended (LBA)";
                case 0x11: return "Hidden FAT12";
                case 0x14: return "Hidden FAT16";
                case 0x17: return "Hidden NTFS";
                case 0x1B: return "Hidden FAT32";
                case 0x1C: return "Hidden FAT32 (LBA)";
                case 0x27: return "Windows RE (Kurtarma)";
                case 0x42: return "Windows Dynamic Disk (LDM)";
                case 0x82: return "Linux Swap";
                case 0x83: return "Linux Native (ext2/3/4)";
                case 0x85: return "Linux Extended";
                case 0x8E: return "Linux LVM";
                case 0xA5: return "FreeBSD";
                case 0xAF: return "macOS HFS/HFS+";
                case 0xEE: return "GPT Koruyucu MBR";
                case 0xEF: return "EFI Sistem Bölümü";
                default: return string.Format("Diğer (0x{0:X2})", type);
            }
        }
    }

    public sealed class ByteDiff
    {
        public int Offset { get; set; }
        public byte OriginalValue { get; set; }
        public byte CurrentValue { get; set; }
        public MbrRegion Region { get; set; }
        public string FieldDescription { get; set; }

        public int FlippedBitCount
        {
            get
            {
                byte xor = (byte)(OriginalValue ^ CurrentValue);
                int count = 0;
                for (int i = 0; i < 8; i++)
                {
                    if (((xor >> i) & 1) != 0)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public string FlippedBitsText
        {
            get
            {
                byte xor = (byte)(OriginalValue ^ CurrentValue);
                List<string> bits = new List<string>();
                for (int i = 7; i >= 0; i--)
                {
                    if (((xor >> i) & 1) != 0)
                    {
                        int oldBit = (OriginalValue >> i) & 1;
                        int newBit = (CurrentValue >> i) & 1;
                        bits.Add(string.Format("b{0}({1}->{2})", i, oldBit, newBit));
                    }
                }
                return string.Join(", ", bits.ToArray());
            }
        }
    }

    public sealed class MbrDocument
    {
        public const int MbrSize = 512;

        private readonly byte[] _original = new byte[MbrSize];
        private readonly byte[] _current = new byte[MbrSize];

        public bool IsLoaded { get; private set; }
        public string SourceLabel { get; private set; }
        public bool IsPhysicalDrive { get; private set; }
        public int PhysicalDriveNumber { get; private set; }
        public uint SectorSize { get; private set; }

        public MbrDocument()
        {
            PhysicalDriveNumber = -1;
            SectorSize = 512;
            SourceLabel = string.Empty;
        }

        public void Load(byte[] sectorData, string sourceLabel, bool isPhysicalDrive, int physicalDriveNumber, uint sectorSize)
        {
            if (sectorData == null || sectorData.Length < MbrSize)
            {
                throw new ArgumentException("MBR verisi en az 512 bayt olmalıdır.", "sectorData");
            }

            Array.Copy(sectorData, 0, _original, 0, MbrSize);
            Array.Copy(sectorData, 0, _current, 0, MbrSize);
            SourceLabel = sourceLabel ?? string.Empty;
            IsPhysicalDrive = isPhysicalDrive;
            PhysicalDriveNumber = physicalDriveNumber;
            SectorSize = sectorSize > 0 ? sectorSize : 512;
            IsLoaded = true;
        }

        public void LoadOverlayIntoCurrent(byte[] overlayData)
        {
            if (overlayData == null || overlayData.Length < MbrSize)
            {
                throw new ArgumentException("Yedek verisi en az 512 bayt olmalıdır.", "overlayData");
            }
            if (!IsLoaded)
            {
                Load(overlayData, "Yüklenen .bin dosyası", false, -1, 512);
                return;
            }
            Array.Copy(overlayData, 0, _current, 0, MbrSize);
        }

        public void CommitCurrentAsOriginal()
        {
            Array.Copy(_current, 0, _original, 0, MbrSize);
        }

        public byte GetByte(int offset)
        {
            ValidateOffset(offset);
            return _current[offset];
        }

        public byte GetOriginalByte(int offset)
        {
            ValidateOffset(offset);
            return _original[offset];
        }

        public void SetByte(int offset, byte value)
        {
            ValidateOffset(offset);
            _current[offset] = value;
        }

        public bool GetBit(int offset, int bitIndex)
        {
            ValidateOffset(offset);
            ValidateBit(bitIndex);
            return ((_current[offset] >> bitIndex) & 1) != 0;
        }

        public bool GetOriginalBit(int offset, int bitIndex)
        {
            ValidateOffset(offset);
            ValidateBit(bitIndex);
            return ((_original[offset] >> bitIndex) & 1) != 0;
        }

        public void ToggleBit(int offset, int bitIndex)
        {
            ValidateOffset(offset);
            ValidateBit(bitIndex);
            _current[offset] ^= (byte)(1 << bitIndex);
        }

        public void SetBit(int offset, int bitIndex, bool value)
        {
            ValidateOffset(offset);
            ValidateBit(bitIndex);
            if (value)
            {
                _current[offset] |= (byte)(1 << bitIndex);
            }
            else
            {
                _current[offset] &= (byte)~(1 << bitIndex);
            }
        }

        public void RevertByte(int offset)
        {
            ValidateOffset(offset);
            _current[offset] = _original[offset];
        }

        public void RevertAll()
        {
            Array.Copy(_original, 0, _current, 0, MbrSize);
        }

        public bool IsByteModified(int offset)
        {
            ValidateOffset(offset);
            return _current[offset] != _original[offset];
        }

        public bool IsBitModified(int offset, int bitIndex)
        {
            ValidateOffset(offset);
            ValidateBit(bitIndex);
            return (((_current[offset] ^ _original[offset]) >> bitIndex) & 1) != 0;
        }

        public byte[] GetCurrentCopy()
        {
            byte[] copy = new byte[MbrSize];
            Array.Copy(_current, 0, copy, 0, MbrSize);
            return copy;
        }

        public byte[] GetOriginalCopy()
        {
            byte[] copy = new byte[MbrSize];
            Array.Copy(_original, 0, copy, 0, MbrSize);
            return copy;
        }

        public List<ByteDiff> GetDiffs()
        {
            List<ByteDiff> diffs = new List<ByteDiff>();
            if (!IsLoaded)
            {
                return diffs;
            }
            for (int i = 0; i < MbrSize; i++)
            {
                if (_current[i] != _original[i])
                {
                    diffs.Add(new ByteDiff
                    {
                        Offset = i,
                        OriginalValue = _original[i],
                        CurrentValue = _current[i],
                        Region = GetRegion(i),
                        FieldDescription = GetFieldDescription(i)
                    });
                }
            }
            return diffs;
        }

        public uint DiskSignature
        {
            get
            {
                return (uint)(_current[0x1B8]
                    | (_current[0x1B9] << 8)
                    | (_current[0x1BA] << 16)
                    | (_current[0x1BB] << 24));
            }
        }

        public ushort BootSignature
        {
            get
            {
                return (ushort)(_current[0x1FE] | (_current[0x1FF] << 8));
            }
        }

        public bool HasValidBootSignature
        {
            get { return _current[0x1FE] == 0x55 && _current[0x1FF] == 0xAA; }
        }

        public bool IsGptProtectiveMbr
        {
            get
            {
                PartitionEntry[] parts = ParsePartitions();
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].PartitionType == 0xEE)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public PartitionEntry[] ParsePartitions()
        {
            PartitionEntry[] entries = new PartitionEntry[4];
            for (int i = 0; i < 4; i++)
            {
                int off = 0x1BE + (i * 16);
                byte startSecCyl = _current[off + 2];
                byte startCylLow = _current[off + 3];
                byte endSecCyl = _current[off + 6];
                byte endCylLow = _current[off + 7];

                entries[i] = new PartitionEntry
                {
                    Index = i + 1,
                    Offset = off,
                    Status = _current[off],
                    StartHead = _current[off + 1],
                    StartSector = startSecCyl & 0x3F,
                    StartCylinder = ((startSecCyl & 0xC0) << 2) | startCylLow,
                    PartitionType = _current[off + 4],
                    EndHead = _current[off + 5],
                    EndSector = endSecCyl & 0x3F,
                    EndCylinder = ((endSecCyl & 0xC0) << 2) | endCylLow,
                    StartLba = ReadUInt32LE(_current, off + 8),
                    SectorCount = ReadUInt32LE(_current, off + 12)
                };
            }
            return entries;
        }

        public static MbrRegion GetRegion(int offset)
        {
            if (offset < 0x1B8) return MbrRegion.BootstrapCode;
            if (offset < 0x1BC) return MbrRegion.DiskSignature;
            if (offset < 0x1BE) return MbrRegion.ReservedNull;
            if (offset < 0x1CE) return MbrRegion.Partition1;
            if (offset < 0x1DE) return MbrRegion.Partition2;
            if (offset < 0x1EE) return MbrRegion.Partition3;
            if (offset < 0x1FE) return MbrRegion.Partition4;
            return MbrRegion.BootSignature;
        }

        public static string GetRegionName(MbrRegion region)
        {
            switch (region)
            {
                case MbrRegion.BootstrapCode: return "Bootstrap Kodu (0x000-0x1B7)";
                case MbrRegion.DiskSignature: return "Disk İmzası / NT Disk ID (0x1B8-0x1BB)";
                case MbrRegion.ReservedNull: return "Ayrılmış / Kopya Koruma (0x1BC-0x1BD)";
                case MbrRegion.Partition1: return "Bölüm 1 Kaydı (0x1BE-0x1CD)";
                case MbrRegion.Partition2: return "Bölüm 2 Kaydı (0x1CE-0x1DD)";
                case MbrRegion.Partition3: return "Bölüm 3 Kaydı (0x1DE-0x1ED)";
                case MbrRegion.Partition4: return "Bölüm 4 Kaydı (0x1EE-0x1FD)";
                case MbrRegion.BootSignature: return "Önyükleme İmzası 0x55AA (0x1FE-0x1FF)";
                default: return "Bilinmeyen";
            }
        }

        public static string GetFieldDescription(int offset)
        {
            if (offset < 0x1B8)
            {
                return string.Format("Bootstrap Makine Kodu [bayt {0}]", offset);
            }
            if (offset < 0x1BC)
            {
                return string.Format("Disk İmzası (NT Disk ID) [bayt {0}/4]", offset - 0x1B8 + 1);
            }
            if (offset < 0x1BE)
            {
                return string.Format("Ayrılmış (Null / 0x5A5A) [bayt {0}/2]", offset - 0x1BC + 1);
            }
            if (offset < 0x1FE)
            {
                int pIndex = ((offset - 0x1BE) / 16) + 1;
                int rel = (offset - 0x1BE) % 16;
                string field;
                switch (rel)
                {
                    case 0: field = "Durum / Aktif Bayrak (0x80=Aktif, 0x00=Pasif)"; break;
                    case 1: field = "Başlangıç CHS — Kafa (Head)"; break;
                    case 2: field = "Başlangıç CHS — Sektör (b0-5) + Silindir Üst (b6-7)"; break;
                    case 3: field = "Başlangıç CHS — Silindir Alt 8 Bit"; break;
                    case 4: field = "Bölüm Tipi (Partition Type ID)"; break;
                    case 5: field = "Bitiş CHS — Kafa (Head)"; break;
                    case 6: field = "Bitiş CHS — Sektör (b0-5) + Silindir Üst (b6-7)"; break;
                    case 7: field = "Bitiş CHS — Silindir Alt 8 Bit"; break;
                    case 8: field = "Başlangıç LBA (Little-Endian bayt 0)"; break;
                    case 9: field = "Başlangıç LBA (Little-Endian bayt 1)"; break;
                    case 10: field = "Başlangıç LBA (Little-Endian bayt 2)"; break;
                    case 11: field = "Başlangıç LBA (Little-Endian bayt 3)"; break;
                    case 12: field = "Sektör Sayısı (Little-Endian bayt 0)"; break;
                    case 13: field = "Sektör Sayısı (Little-Endian bayt 1)"; break;
                    case 14: field = "Sektör Sayısı (Little-Endian bayt 2)"; break;
                    case 15: field = "Sektör Sayısı (Little-Endian bayt 3)"; break;
                    default: field = "Bilinmeyen"; break;
                }
                return string.Format("Bölüm {0} — {1}", pIndex, field);
            }
            if (offset == 0x1FE)
            {
                return "Önyükleme İmzası Bayt 0 (Standart: 0x55)";
            }
            return "Önyükleme İmzası Bayt 1 (Standart: 0xAA)";
        }

        public static string ToBinaryString(byte value)
        {
            char[] chars = new char[8];
            for (int i = 0; i < 8; i++)
            {
                chars[i] = ((value >> (7 - i)) & 1) != 0 ? '1' : '0';
            }
            return new string(chars);
        }

        private static uint ReadUInt32LE(byte[] data, int offset)
        {
            return (uint)(data[offset]
                | (data[offset + 1] << 8)
                | (data[offset + 2] << 16)
                | (data[offset + 3] << 24));
        }

        private static void ValidateOffset(int offset)
        {
            if (offset < 0 || offset >= MbrSize)
            {
                throw new ArgumentOutOfRangeException("offset", "Ofset 0..511 aralığında olmalıdır.");
            }
        }

        private static void ValidateBit(int bitIndex)
        {
            if (bitIndex < 0 || bitIndex > 7)
            {
                throw new ArgumentOutOfRangeException("bitIndex", "Bit indeksi 0..7 aralığında olmalıdır.");
            }
        }
    }
}
