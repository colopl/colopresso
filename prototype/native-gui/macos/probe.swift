// Temporary: measures what the Accessibility API, which AppleScript uses, can do with the app in the background.
import AppKit
import ApplicationServices

func get(_ e: AXUIElement, _ n: String) -> AnyObject? { var v: AnyObject?; return AXUIElementCopyAttributeValue(e, n as CFString, &v) == .success ? v : nil }
func kids(_ e: AXUIElement) -> [AXUIElement] { get(e, kAXChildrenAttribute) as? [AXUIElement] ?? [] }
func find(_ e: AXUIElement, _ match: (AXUIElement) -> Bool) -> AXUIElement? {
    if match(e) { return e }
    for k in kids(e) { if (get(k, kAXRoleAttribute) as? String) != "AXMenuBar", let f = find(k, match) { return f } }
    return nil
}
let pid = pid_t(CommandLine.arguments[1])!; let app = AXUIElementCreateApplication(pid)
func byID(_ id: String) -> AXUIElement? { find(app) { get($0, "AXIdentifier") as? String == id } }
func wait(_ what: String, _ s: Double = 8, _ f: () -> AXUIElement?) -> AXUIElement? { let end = Date() + s; while Date() < end { if let e = f() { return e }; usleep(100_000) }; print("  not found: \(what)"); return nil }
func time<T>(_ name: String, _ f: () -> T) -> T { let t = Date(); let r = f(); print(String(format: "%6.0f ms  %@ -> %@", Date().timeIntervalSince(t) * 1000, name, String(describing: r).prefix(90) as CVarArg)); return r }
func press(_ id: String) -> String { guard let e = wait(id, 8, { byID(id) }) else { return "missing" }; return "AXPress \(AXUIElementPerformAction(e, kAXPressAction as CFString).rawValue)" }
func text(_ id: String) -> String { byID(id).flatMap { get($0, kAXValueAttribute) as? String } ?? "nil" }
func isFront() -> Bool { NSWorkspace.shared.frontmostApplication?.processIdentifier == pid }

setvbuf(stdout, nil, _IONBF, 0)
print("trusted:", AXIsProcessTrusted(), "| front:", NSWorkspace.shared.frontmostApplication?.localizedName ?? "-", "| app in front:", isFront())
_ = time("find selectFolder") { wait("selectFolder", 20) { byID("selectFolder") } != nil }
_ = time("select PNG") { () -> String in
    guard var e = byID("format-PNG") else { return "missing" }
    while (get(e, kAXRoleAttribute) as? String) != "AXRow" { guard let p = get(e, kAXParentAttribute) else { return "no row" }; e = p as! AXUIElement }
    return "AXSelected \(AXUIElementSetAttributeValue(e, kAXSelectedAttribute as CFString, kCFBooleanTrue).rawValue)"
}
_ = time("open advanced settings") { press("advancedSettings") }
_ = time("set the level to 3") { () -> String in
    guard let e = wait("level", 8, { byID("setting-pngx_level") }) else { return "missing" }
    return "AXValue \(AXUIElementSetAttributeValue(e, kAXValueAttribute as CFString, "3" as CFTypeRef).rawValue)"
}
sleep(1); print("  settingsChanged:", text("settingsChanged"))
_ = time("open the question for a name") { press("profileSave") }
func nameField() -> AXUIElement? { find(app) { (get($0, kAXRoleAttribute) as? String) == "AXTextField" && ((get($0, kAXPlaceholderValueAttribute) as? String)?.contains("プロファイル") == true || get($0, "AXIdentifier") as? String == "profileNameInput") } }
func confirm() -> String {
    guard let b = find(app, { (get($0, kAXRoleAttribute) as? String) == "AXButton" && (get($0, kAXTitleAttribute) as? String) == "保存" }) else { return "no button" }
    return "AXPress \(AXUIElementPerformAction(b, kAXPressAction as CFString).rawValue)"
}
if let f = wait("name field", 8, nameField) {
    _ = time("set the name as AppleScript would") { "AXValue \(AXUIElementSetAttributeValue(f, kAXValueAttribute as CFString, "fast" as CFTypeRef).rawValue)" }
    _ = time("confirm") { confirm() }; sleep(1); print("  settingsMessage:", text("settingsMessage"))
}
if text("settingsMessage") == "nil", press("profileSave").hasPrefix("AXPress"), let f = wait("name field", 8, nameField) {
    _ = time("type the name to the process") { () -> String in
        let focus = AXUIElementSetAttributeValue(f, kAXFocusedAttribute as CFString, kCFBooleanTrue).rawValue
        for c in "fast" { for down in [true, false] { let e = CGEvent(keyboardEventSource: nil, virtualKey: 0, keyDown: down)!; var u = Array(String(c).utf16); e.keyboardSetUnicodeString(stringLength: u.count, unicodeString: &u); e.postToPid(pid) }; usleep(30_000) }
        return "focus \(focus), field: \(get(f, kAXValueAttribute) as? String ?? "nil")"
    }
    usleep(300_000); print("  field after typing:", get(f, kAXValueAttribute) as? String ?? "nil")
    _ = time("confirm") { confirm() }; sleep(1); print("  settingsMessage:", text("settingsMessage"))
}
print("app in front at the end:", isFront())
