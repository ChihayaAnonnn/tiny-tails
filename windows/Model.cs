using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.Json;
using Microsoft.Win32;

static class Store
{
    public static readonly string OverrideFolder = Environment.GetEnvironmentVariable("TINYTAILS_DIR") ?? Environment.GetEnvironmentVariable("CATCURSOR_DIR");
    public static readonly string Folder = OverrideFolder ?? DefaultFolder(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
    static Store() { Directory.CreateDirectory(Folder); }

    // Import the original app's data only on first launch. Never overwrite a TinyTails profile.
    internal static string DefaultFolder(string root)
    {
        string folder = Path.Combine(root, "TinyTails"), old = Path.Combine(root, "Cat Cursor");
        if (Directory.Exists(folder) || !Directory.Exists(old)) return folder;
        string staging = Path.Combine(root, "TinyTails-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var file in Directory.EnumerateFiles(old))
            {
                string name = Path.GetFileName(file);
                if (name is "settings.json" or "styles.json" || Guid.TryParse(Path.GetFileNameWithoutExtension(name), out _))
                    File.Copy(file, Path.Combine(staging, name));
            }
            string languages = Path.Combine(old, "Languages");
            if (Directory.Exists(languages))
            {
                string target = Directory.CreateDirectory(Path.Combine(staging, "Languages")).FullName;
                foreach (var file in Directory.EnumerateFiles(languages, "*.json"))
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }
            Directory.Move(staging, folder);
        }
        catch (IOException) when (Directory.Exists(folder)) { } // Another instance finished first.
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        return folder;
    }
    // Settings use public fields, including in existing .NET Framework installations.
    internal static readonly JsonSerializerOptions Json = new() { IncludeFields = true, PropertyNameCaseInsensitive = true };

    public static void Write(string name, object o)
    {
        string p = Path.Combine(Folder, name), t = p + ".new";
        File.WriteAllText(t, JsonSerializer.Serialize(o, Json));
        if (File.Exists(p)) File.Replace(t, p, null); else File.Move(t, p);
    }
}

enum PetMode { Pointer, Autonomous }

sealed class Settings
{
    public string selected = "midnight", language = "", look = "yarn", toy = "yarn";       // no language follows the computer
    public volatile PetMode mode = PetMode.Pointer;
    public bool enabled = true, hidePointer = true, showDot = true, hideTyping = true, naps = true, sounds = false;
    public double size = 72, opacity = 1, soundVolume = 0.5;
    public volatile int desktopFps = FrameClock.DefaultDesktop; // read by the overlay thread
    public string[] recentColours = Array.Empty<string>();
    public int previewFps = FrameClock.FollowDisplay;
}

sealed class Model
{
    public Settings set = new Settings();
    /// The chosen design, for drawings that don't know the model.
    public static volatile bool Red = true;
    public static string Accent => Red ? "C23A54" : "E5B437";
    public void Dress(string look) { set.look = look; Red = look != "parts"; SaveSoon(); }
    public readonly List<Style> custom = new List<Style>();
    volatile Style now = Style.Builtins[0];
    public Style Current => now;                    // the cat's thread reads this, so a style is replaced, never changed in place
    public event Action Changed;                    // selected style, library or shared settings
    public event Action Toggled, Spoke;             // Spoke: another language was chosen
    Timer saving;

    public Model()
    {
        string s = Path.Combine(Store.Folder, "settings.json"), l = Path.Combine(Store.Folder, "styles.json");
        try { if (File.Exists(s)) set = JsonSerializer.Deserialize<Settings>(File.ReadAllText(s), Store.Json) ?? set; } catch (Exception e) when (e is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException) { }
        set.size = Math.Max(36, Math.Min(150, set.size)); set.opacity = Math.Max(0.3, Math.Min(1, set.opacity)); set.soundVolume = Math.Max(0.05, Math.Min(1, set.soundVolume));
        if (!Enum.IsDefined(set.mode)) set.mode = PetMode.Pointer;
        if (!FrameClock.Limits.Contains(set.desktopFps)) set.desktopFps = FrameClock.DefaultDesktop;
        if (set.previewFps != FrameClock.FollowDisplay && !FrameClock.Limits.Contains(set.previewFps)) set.previewFps = FrameClock.FollowDisplay;
        Lang.Use(set.language); Red = set.look != "parts";
        try { if (File.Exists(l)) custom.AddRange(JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(l)).Select(Style.FromJson)); }
        catch (Exception e) when (!(e is OutOfMemoryException)) { custom.Clear(); try { File.Copy(l, Path.Combine(Store.Folder, "styles-unreadable-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".json")); } catch (IOException) { } }
        now = Find();
    }
    Style Find() => custom.Concat(Style.Builtins).FirstOrDefault(x => x.id == set.selected) ?? Style.Builtins[0];
    public IEnumerable<Style> All => Style.Builtins.Concat(custom);
    void Touch() { now = Find(); SaveSoon(); Changed?.Invoke(); }
    public void Select(string id) { set.selected = id; Touch(); }

    /// Changing a built-in style makes a copy first, so the originals always stay.
    public void Edit(Action<Style> change)
    {
        var old = now; var s = old.Copy(); change(s);
        if (s.Key == old.Key) return;
        if (s.IsBuiltin) { s.id = NewId(); if (s.name == old.name) s.name = Lang.L("edit.copyName", "name", old.Title); custom.Add(s); set.selected = s.id; }
        else { int i = custom.FindIndex(x => x.id == s.id); if (i < 0) return; custom[i] = s; }
        Touch();
    }
    static string NewId() => Guid.NewGuid().ToString().ToUpperInvariant();
    public void Add(Style s) { custom.Add(s); Select(s.id); }
    public void Duplicate() { var s = now.Copy(); s.id = NewId(); s.name = CopyName(now.Title); Add(s); }
    /// "My Fox", and not "My My Fox" for a copy of a copy.
    public static string CopyName(string n)
    {
        var around = Lang.L("edit.copyName").Split(new[] { "{name}" }, StringSplitOptions.None); string a = around[0], b = around[around.Length - 1];
        return (a + b) != "" && n.StartsWith(a, StringComparison.Ordinal) && n.EndsWith(b, StringComparison.Ordinal) && n.Length > a.Length + b.Length ? n : Lang.L("edit.copyName", "name", n);
    }
    public void Speak(string id) { set.language = id; Lang.Use(id); SaveSoon(); Spoke?.Invoke(); }
    public void Remove(Style s) { custom.RemoveAll(x => x.id == s.id); if (set.selected == s.id) set.selected = "midnight"; Touch(); }
    public void UsePicture(string file) { string n = NewId() + Path.GetExtension(file); File.Copy(file, Path.Combine(Store.Folder, n)); Edit(s => { s.animal = Animal.picture; s.imageFile = n; }); }

    public event Action SizeChanged;
    public void SetSize(double value)
    {
        if (set.size == value) return;
        set.size = value; SaveSoon(); SizeChanged?.Invoke();
    }
    public void SetMode(PetMode mode)
    {
        if (set.mode == mode) return;
        set.mode = mode;
        SaveSoon();
        Changed?.Invoke();
    }
    public void Toggle(bool on) { if (set.enabled == on) return; set.enabled = on; SaveSoon(); Toggled?.Invoke(); }
    // Each unmute starts a fresh session. A queued sound from before mute must never resume.
    volatile CancellationTokenSource soundSession = new CancellationTokenSource();
    internal CancellationToken SoundToken => soundSession.Token;
    public void SetSounds(bool on)
    {
        if (set.sounds == on) return;
        if (on) soundSession = new CancellationTokenSource();
        set.sounds = on;
        if (!on) soundSession.Cancel();
        SaveSoon(); Changed?.Invoke();
    }
    public void Sound(Act a)
    {
        var token = SoundToken;
        if (set.sounds) Sounds.Play(a, now.animal, set.soundVolume, token);
    }

    public void SaveSoon() { if (saving == null) saving = new Timer(_ => Save()); saving.Change(400, Timeout.Infinite); }
    public void Save()
    {
        lock (custom) try { Store.Write("settings.json", set); Store.Write("styles.json", custom.ToArray().Select(s => s.ToJson()).ToArray()); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }        // disk full or locked: try again at the next change
    }

    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public bool AtLogin
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k?.GetValue("TinyTails") is string s && s.IndexOf(Program.Exe, StringComparison.OrdinalIgnoreCase) >= 0; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(Run)) if (value) k.SetValue("TinyTails", "\"" + Program.Exe + "\" --background"); else k.DeleteValue("TinyTails", false); }
    }
}
