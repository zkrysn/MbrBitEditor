using System;
using System.Collections.Generic;
using MbrBitEditor;

internal static class MbrTests
{
    private static int _passed;
    private static int _failed;

    private static void Assert(bool condition, string message)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine("  [OK] " + message);
        }
        else
        {
            _failed++;
            Console.WriteLine("  [FAIL] " + message);
        }
    }

    private static byte[] BuildSampleMbr()
    {
        byte[] mbr = new byte[512];
        // Bootstrap sample bytes
        mbr[0] = 0x33;
        mbr[1] = 0xC0;
        mbr[2] = 0x8E;

        // Disk signature 0x12345678 (little-endian: 78 56 34 12)
        mbr[0x1B8] = 0x78;
        mbr[0x1B9] = 0x56;
        mbr[0x1BA] = 0x34;
        mbr[0x1BB] = 0x12;

        // Partition 1 at 0x1BE: Active (0x80), NTFS (0x07), Start LBA = 2048 (0x00000800), Sectors = 209715200 (100 GiB)
        mbr[0x1BE] = 0x80;
        mbr[0x1BF] = 0x20; // start head
        mbr[0x1C0] = 0x21; // start sector=33, cyl high=0
        mbr[0x1C1] = 0x00; // start cyl low=0
        mbr[0x1C2] = 0x07; // NTFS
        mbr[0x1C6] = 0x00;
        mbr[0x1C7] = 0x08;
        mbr[0x1C8] = 0x00;
        mbr[0x1C9] = 0x00; // LBA 2048
        uint sectors = 209715200; // 100 GiB @ 512 B/s
        mbr[0x1CA] = (byte)(sectors & 0xFF);
        mbr[0x1CB] = (byte)((sectors >> 8) & 0xFF);
        mbr[0x1CC] = (byte)((sectors >> 16) & 0xFF);
        mbr[0x1CD] = (byte)((sectors >> 24) & 0xFF);

        // Boot signature 0x55 0xAA
        mbr[0x1FE] = 0x55;
        mbr[0x1FF] = 0xAA;
        return mbr;
    }

    private static int Main()
    {
        Console.WriteLine("=== MbrBitEditor Birim Testleri ===");

        MbrDocument doc = new MbrDocument();
        byte[] sample = BuildSampleMbr();
        doc.Load(sample, "test.bin", false, -1, 512);

        Assert(doc.IsLoaded, "Belge yüklendi");
        Assert(doc.DiskSignature == 0x12345678u, "Disk imzası little-endian doğru okundu (0x12345678)");
        Assert(doc.HasValidBootSignature, "Önyükleme imzası 0x55AA geçerli");
        Assert(!doc.IsGptProtectiveMbr, "Standart MBR (GPT koruyucu değil)");

        PartitionEntry[] parts = doc.ParsePartitions();
        Assert(parts.Length == 4, "4 bölüm kaydı ayrıştırıldı");
        Assert(parts[0].IsBootable, "Bölüm 1 aktif (0x80)");
        Assert(parts[0].PartitionType == 0x07, "Bölüm 1 tipi NTFS (0x07)");
        Assert(parts[0].StartLba == 2048u, "Bölüm 1 başlangıç LBA = 2048");
        Assert(parts[0].SectorCount == 209715200u, "Bölüm 1 sektör sayısı = 209715200");
        Assert(parts[0].StartSector == 33 && parts[0].StartHead == 32, "Bölüm 1 CHS doğru ayrıştırıldı");
        Assert(parts[1].IsEmpty && parts[2].IsEmpty && parts[3].IsEmpty, "Bölüm 2-4 boş");

        // Bit manipulation tests
        Assert(doc.GetBit(0x1BE, 7), "0x1BE bit 7 başlangıçta 1 (0x80)");
        Assert(!doc.GetBit(0x1BE, 0), "0x1BE bit 0 başlangıçta 0");
        doc.ToggleBit(0x1BE, 7); // 0x80 -> 0x00
        Assert(doc.GetByte(0x1BE) == 0x00, "Bit 7 çevrilince 0x80 -> 0x00 oldu");
        Assert(doc.IsByteModified(0x1BE), "0x1BE değiştirildi olarak işaretlendi");
        Assert(doc.IsBitModified(0x1BE, 7), "0x1BE bit 7 değiştirildi olarak işaretlendi");
        Assert(!doc.IsBitModified(0x1BE, 6), "0x1BE bit 6 değişmedi");

        // Flip boot signature bit
        doc.ToggleBit(0x1FF, 0); // 0xAA (10101010) -> 0xAB (10101011)
        Assert(!doc.HasValidBootSignature, "0x1FF bit 0 çevrilince imza geçersiz oldu");
        Assert(doc.GetByte(0x1FF) == 0xAB, "0x1FF yeni değeri 0xAB");

        List<ByteDiff> diffs = doc.GetDiffs();
        Assert(diffs.Count == 2, "Diff sayısı = 2 bayt");
        Assert(diffs[0].Offset == 0x1BE && diffs[0].FlippedBitCount == 1, "Diff[0] ofset 0x1BE, 1 bit");
        Assert(diffs[1].Offset == 0x1FF && diffs[1].FlippedBitCount == 1, "Diff[1] ofset 0x1FF, 1 bit");

        // Revert single byte
        doc.RevertByte(0x1FF);
        Assert(doc.HasValidBootSignature, "0x1FF geri alınınca imza tekrar geçerli");
        Assert(doc.GetDiffs().Count == 1, "Tek bayt geri alınınca diff sayısı 1");

        // Revert all
        doc.RevertAll();
        Assert(doc.GetDiffs().Count == 0, "Tümünü geri alınca diff sayısı 0");

        // GPT protective detection
        doc.SetByte(0x1C2, 0xEE);
        Assert(doc.IsGptProtectiveMbr, "Tip 0xEE yazılınca GPT Koruyucu MBR algılandı");
        doc.RevertAll();

        // Region checks
        Assert(MbrDocument.GetRegion(0x000) == MbrRegion.BootstrapCode, "0x000 -> BootstrapCode");
        Assert(MbrDocument.GetRegion(0x1B8) == MbrRegion.DiskSignature, "0x1B8 -> DiskSignature");
        Assert(MbrDocument.GetRegion(0x1BC) == MbrRegion.ReservedNull, "0x1BC -> ReservedNull");
        Assert(MbrDocument.GetRegion(0x1BE) == MbrRegion.Partition1, "0x1BE -> Partition1");
        Assert(MbrDocument.GetRegion(0x1EE) == MbrRegion.Partition4, "0x1EE -> Partition4");
        Assert(MbrDocument.GetRegion(0x1FE) == MbrRegion.BootSignature, "0x1FE -> BootSignature");
        Assert(MbrDocument.ToBinaryString(0xA5) == "10100101", "ToBinaryString(0xA5) == 10100101");

        // Native P/Invoke smoke test (does not write anything!)
        try
        {
            List<PhysicalDriveInfo> drives = NativeDisk.EnumeratePhysicalDrives();
            Assert(drives != null, string.Format("NativeDisk.EnumeratePhysicalDrives çalıştı (bulunan disk: {0})", drives.Count));
        }
        catch (Exception ex)
        {
            Assert(false, "NativeDisk.EnumeratePhysicalDrives hata verdi: " + ex.Message);
        }

        Console.WriteLine(string.Format("=== Sonuç: {0} geçti, {1} başarısız ===", _passed, _failed));
        return _failed == 0 ? 0 : 1;
    }
}
