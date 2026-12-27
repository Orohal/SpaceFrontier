using System.Diagnostics;

string godot = @"D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe";
string serverProject = @"D:\tmp\SPACE FRONTIER\DedicatedServer";

if (!File.Exists(godot))
{
    Console.Error.WriteLine("Godot nicht gefunden: " + godot);
    Console.Error.WriteLine("Bitte Pfad in der Verknuepfung/Launcher anpassen.");
    Environment.Exit(2);
}
if (!Directory.Exists(serverProject))
{
    Console.Error.WriteLine("Serverprojekt nicht gefunden: " + serverProject);
    Environment.Exit(2);
}

var psi = new ProcessStartInfo
{
    FileName = godot,
    UseShellExecute = false,
};
psi.ArgumentList.Add("--headless");
psi.ArgumentList.Add("--path");
psi.ArgumentList.Add(serverProject);

Console.WriteLine("Starte SPACE FRONTIER Dedicated Server...");
using var p = Process.Start(psi);
if (p == null) { Console.Error.WriteLine("Start fehlgeschlagen."); Environment.Exit(1); }
p.WaitForExit();
Environment.Exit(p.ExitCode);
