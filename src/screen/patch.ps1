# Local modifications to scrcpy 5.1 (Apache-2.0). Applied to a fresh copy at build time.
param([string]$Source)
function Update-ScreenSource([string]$Name,[hashtable]$Edits) {
    $path=Join-Path $Source $Name
    $text=[IO.File]::ReadAllText($path)
    foreach($key in $Edits.Keys){
        if(!$text.Contains($key)){throw "scrcpy 5.1 source did not match $Name ($key)"}
        $text=$text.Replace($key,$Edits[$key])
    }
    [IO.File]::WriteAllText($path,"// Modified for Andows latest-frame delivery." + [Environment]::NewLine + $text)
}
Update-ScreenSource 'video\NewDisplayCapture.java' @{
    'if (displayTransform != null) {'='if (displayTransform == null) displayTransform = AffineMatrix.IDENTITY; {'
    'int virtualDisplayId = vd.getDisplay().getDisplayId();'='int virtualDisplayId = vd.getDisplay().getDisplayId(); LatestFrame.bind(virtualDisplayId);'
    'displayMonitor.stopAndRelease();'='LatestFrame.unbind(); displayMonitor.stopAndRelease();'
}
Update-ScreenSource 'control\Controller.java' @{
    'int type = msg.getType();'='com.genymobile.scrcpy.video.LatestFrame.interactive(); int type = msg.getType();'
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
