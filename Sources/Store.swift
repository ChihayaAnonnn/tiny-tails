import Foundation

enum Store {
    private static let env = ProcessInfo.processInfo.environment
    static let overrideFolder = env["TINYTAILS_DIR"] ?? env["CATCURSOR_DIR"]
    private static let testSuite = "local.tinytails.test." + UUID().uuidString

    static let settings: UserDefaults = {
        if overrideFolder != nil { return UserDefaults(suiteName: testSuite)! }
        let defaults = UserDefaults.standard
        if let id = Bundle.main.bundleIdentifier, id == "local.tinytails",
           defaults.persistentDomain(forName: id)?["imported"] == nil {
            // Only import preferences owned by the old app. Preserve any TinyTails values.
            let old = defaults.persistentDomain(forName: "local.catcursor") ?? [:]
            for key in ["selected", "enabled", "size", "opacity", "hidePointer", "showDot",
                        "hideTyping", "naps", "sounds", "soundVolume", "language", "look", "toy"]
                where defaults.object(forKey: key) == nil {
                if let value = old[key] { defaults.set(value, forKey: key) }
            }
            defaults.set(true, forKey: "imported")
        }
        return defaults
    }()

    static func endTest() {
        if overrideFolder != nil { settings.removePersistentDomain(forName: testSuite) }
    }

    static let folder: URL = {
        let files = FileManager.default
        if let path = overrideFolder {
            let url = URL(fileURLWithPath: path, isDirectory: true)
            try? files.createDirectory(at: url, withIntermediateDirectories: true)
            return url
        }
        let root = files.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        do { return try profile(in: root) }
        catch {
            NSLog("TinyTails could not import the previous profile: %@", error.localizedDescription)
            return root.appendingPathComponent("TinyTails", isDirectory: true)
        }
    }()

    /// Publish the imported profile in one move. A failed copy can be retried on startup.
    static func profile(in root: URL) throws -> URL {
        let files = FileManager.default, folder = root.appendingPathComponent("TinyTails", isDirectory: true)
        if files.fileExists(atPath: folder.path) { return folder }
        let old = root.appendingPathComponent("Cat Cursor", isDirectory: true)
        guard files.fileExists(atPath: old.path) else {
            try files.createDirectory(at: folder, withIntermediateDirectories: true)
            return folder
        }
        let temp = root.appendingPathComponent("TinyTails-" + UUID().uuidString)
        try files.createDirectory(at: temp, withIntermediateDirectories: false)
        defer { try? files.removeItem(at: temp) }
        func copy(_ source: URL, to target: URL, accept: (URL) -> Bool) throws {
            let contents = try files.contentsOfDirectory(at: source, includingPropertiesForKeys: [.isRegularFileKey])
            for url in contents where accept(url) {
                guard try url.resourceValues(forKeys: [.isRegularFileKey]).isRegularFile == true else { continue }
                try files.copyItem(at: url, to: target.appendingPathComponent(url.lastPathComponent))
            }
        }
        try copy(old, to: temp) {
            $0.lastPathComponent == "styles.json" || UUID(uuidString: $0.deletingPathExtension().lastPathComponent) != nil
        }
        let languages = old.appendingPathComponent("Languages")
        if files.fileExists(atPath: languages.path) {
            let target = temp.appendingPathComponent("Languages")
            try files.createDirectory(at: target, withIntermediateDirectories: false)
            try copy(languages, to: target) { $0.pathExtension == "json" }
        }
        do { try files.moveItem(at: temp, to: folder) }
        catch { if !files.fileExists(atPath: folder.path) { throw error } }
        return folder
    }
}
