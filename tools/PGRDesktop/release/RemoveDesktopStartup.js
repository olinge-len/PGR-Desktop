function RemoveDesktopStartup() {
    var shell = new ActiveXObject("WScript.Shell");
    var entry = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\\PGR Desktop Community";
    var expected = '"' + Session.Property("INSTALLFOLDER") + 'PGRDesktop.exe"';
    try {
        if (String(shell.RegRead(entry)).toLowerCase() === expected.toLowerCase()) {
            shell.RegDelete(entry);
        }
    } catch (error) {
        // This entry is optional and may already be absent.
    }
    return 0;
}
