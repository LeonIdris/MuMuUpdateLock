using System;
using System.IO;

class Tests {
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Reject(Installation install, string name) {
        try { install.Read(); }
        catch (IOException) { Check(true, name); return; }
        throw new Exception(name);
    }

    static void Main() {
        string root = Path.GetFullPath(Path.Combine("build", "模拟 安装 " + Guid.NewGuid()));
        string folder = Directory.CreateDirectory(Path.Combine(root, "nx_main")).FullName;
        var x = new Installation(folder);
        string sample = typeof(Tests).Assembly.Location;
        File.Copy(sample, Path.Combine(folder, "MuMuNxMain.exe"));
        File.Copy(sample, x.Target);
        Check(x.Root == root && x.Read() == Installation.Mode.Open, "custom path");
        x.Change(Installation.Mode.Open);
        Check(x.Read() == Installation.Mode.Locked, "lock");
        x.Change(Installation.Mode.Locked);
        Check(x.Read() == Installation.Mode.Open, "unlock");
        Check(Convert.ToBase64String(File.ReadAllBytes(x.Target)) ==
              Convert.ToBase64String(File.ReadAllBytes(sample)), "identical bytes");
        x.Change(Installation.Mode.Open);
        Directory.Move(x.Target, x.Stage);
        Check(x.Read() == Installation.Mode.Pending, "interruption");
        x.Change(Installation.Mode.Pending);
        Check(x.Read() == Installation.Mode.Open, "recovery");
        x.Change(Installation.Mode.Open);
        File.AppendAllText(x.Backup, "modified");
        Reject(x, "changed backup");
        Directory.Move(x.Target, x.Stage);
        File.Copy(x.Backup, x.Target);
        Reject(x, "conflicting files");
        Console.WriteLine("Fixture: " + root);
    }
}
