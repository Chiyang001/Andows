# Local modifications to scrcpy 5.1 (Apache-2.0). Applied to a fresh copy at build time.
param([string]$Source)
function Update-ScreenSource([string]$Name,[hashtable]$Edits) {
    $path=Join-Path $Source $Name
    $text=[IO.File]::ReadAllText($path)
    foreach($key in $Edits.Keys){
        if(!$text.Contains($key)){throw "scrcpy 5.1 source did not match $Name ($key)"}
        $text=$text.Replace($key,$Edits[$key])
    }
    [IO.File]::WriteAllText($path,"// Modified for Andows display and input." + [Environment]::NewLine + $text)
}
Update-ScreenSource 'video\NewDisplayCapture.java' @{
    # Some images only expose ordinary public displays to the shell. Keep
    # per-display focus and local IME only on systems granting trusted displays.
    'if (Build.VERSION.SDK_INT >= AndroidVersions.API_33_ANDROID_13) {'=@'
if (Build.VERSION.SDK_INT >= AndroidVersions.API_33_ANDROID_13
                    && android.content.pm.PackageManager.PERMISSION_GRANTED == com.genymobile.scrcpy.FakeContext.get()
                        .checkCallingOrSelfPermission("android.permission.ADD_TRUSTED_DISPLAY")) {
'@
    'if (displayImePolicy != -1) {'='if (displayImePolicy != -1 && (flags & VIRTUAL_DISPLAY_FLAG_TRUSTED) != 0) {'
    'private final String vdName;'='private final String vdName; private final boolean directSurface;'
    'this.vdName = options.getVDName();'=@'
String name = options.getVDName();
        this.directSurface = name != null && name.startsWith("direct:andows.");
        this.vdName = directSurface ? name.substring("direct:".length()) : name;
'@
    'if (displayTransform != null) {'=@'
if (!directSurface && displayTransform == null) displayTransform = AffineMatrix.IDENTITY;
        if (displayTransform != null) {
'@
    'int virtualDisplayId = vd.getDisplay().getDisplayId();'='int virtualDisplayId = vd.getDisplay().getDisplayId(); LatestFrame.bind(virtualDisplayId);'
    'displayMonitor.stopAndRelease();'='LatestFrame.unbind(); displayMonitor.stopAndRelease();'
}
Update-ScreenSource 'control\Controller.java' @{
    'int type = msg.getType();'='com.genymobile.scrcpy.video.LatestFrame.interactive(); int type = msg.getType();'
    'private final boolean clipboardAutosync;'='private final boolean clipboardAutosync; private final com.genymobile.scrcpy.wrappers.AndowsInput keyboard = new com.genymobile.scrcpy.wrappers.AndowsInput();'
    'this.clipboardAutosync = options.getClipboardAutosync();'='this.clipboardAutosync = false;'
    'private int injectText(String text) {'=@'
private int injectText(String text) {
        if (keyboard.commit(getActionDisplayId(), text)) return text.length();
'@
    'Ln.w("Could not inject char u+" + String.format("%04x", (int) c));'='// Do not log typed characters.'
    'private boolean setClipboard(String text, boolean paste, long sequence) {'=@'
private boolean setClipboard(String text, boolean paste, long sequence) {
        if (sequence == ControlMessage.SEQUENCE_INVALID && keyboard.paste(getActionDisplayId(), text, paste)) return true;
'@
    'private boolean injectKeycode(int action, int keycode, int repeat, int metaState) {'=@'
private boolean injectKeycode(int action, int keycode, int repeat, int metaState) {
        if (keyboard.consumeKey(action, keycode, metaState)) return true;
'@
}
Update-ScreenSource 'wrappers\ActivityManager.java' @{
    'public IContentProvider getContentProviderExternal(String name, IBinder token) {'=@'
public IContentProvider getContentProviderExternal(String name, IBinder token) {
        return getContentProviderExternal(name, token, FakeContext.ROOT_UID);
    }

    void releaseProfileProvider(String name, IBinder token, int user) throws ReflectiveOperationException {
        manager.getClass().getMethod("removeContentProviderExternalAsUser", String.class, IBinder.class, int.class)
                .invoke(manager, name, token, user);
    }

    IContentProvider getContentProviderExternal(String name, IBinder token, int user) {
'@
    'name, FakeContext.ROOT_UID, token'='name, user, token'
}
Update-ScreenSource 'wrappers\ContentProvider.java' @{
    'private Bundle call(String callMethod, String arg, Bundle extras)'='Bundle call(String callMethod, String arg, Bundle extras)'
    '"settings", callMethod, arg, extras'='name, callMethod, arg, extras'
}
Update-ScreenSource 'opengl\OpenGLRunner.java' @{
    'private boolean stopped;'='private boolean stopped; private com.genymobile.scrcpy.video.LatestFrame latest;'
    'surfaceTexture.setOnFrameAvailableListener(surfaceTexture -> {'='latest = new com.genymobile.scrcpy.video.LatestFrame(handler, () -> render(outputSize)); surfaceTexture.setOnFrameAvailableListener(surfaceTexture -> {'
    '            render(outputSize);'='            latest.available();'
    'stopped = true;'='stopped = true; latest.release();'
}
Update-ScreenSource 'video\SurfaceEncoder.java' @{
    'format.setLong(MediaFormat.KEY_REPEAT_PREVIOUS_FRAME_AFTER, REPEAT_FRAME_DELAY_US);'='// Repeated frames would acknowledge inputs that were never queued.'
    'firstFrameSent = true;'='LatestFrame.encoded(); firstFrameSent = true;'
}
