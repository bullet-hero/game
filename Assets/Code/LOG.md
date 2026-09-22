0001.01.01 00:00:00.000 -1 -1 Info  --------- beginning of main
2026.09.23 00:25:20.974 15720 15720 Error Zygote process_name_ptr:15720 com.vertoker.BulletHero
2026.09.23 00:25:20.987 15720 15720 Info oker.BulletHero Late-enabling -Xcheck:jni
2026.09.23 00:25:21.031 15720 15720 Info oker.BulletHero Using generational CollectorTypeCC GC.
2026.09.23 00:25:21.052 15720 15720 Debug nativeloader Load libframework-connectivity-tiramisu-jni.so using APEX ns com_android_tethering for caller /apex/com.android.tethering/javalib/framework-connectivity-t.jar: ok
2026.09.23 00:25:21.065 15720 15720 Warn System.err android.system.ErrnoException: open failed: ENOENT (No such file or directory)
2026.09.23 00:25:21.067 15720 15720 Warn System.err 	at libcore.io.Linux.open(Native Method)
2026.09.23 00:25:21.067 15720 15720 Warn System.err 	at libcore.io.ForwardingOs.open(ForwardingOs.java:579)
2026.09.23 00:25:21.067 15720 15720 Warn System.err 	at libcore.io.BlockGuardOs.open(BlockGuardOs.java:274)
2026.09.23 00:25:21.068 15720 15720 Warn System.err 	at libcore.io.ForwardingOs.open(ForwardingOs.java:579)
2026.09.23 00:25:21.068 15720 15720 Warn System.err 	at android.app.ActivityThread$AndroidOs.open(ActivityThread.java:8381)
2026.09.23 00:25:21.068 15720 15720 Warn System.err 	at android.system.Os.open(Os.java:524)
2026.09.23 00:25:21.069 15720 15720 Warn System.err 	at android.os.perfdebug.PerfDebugMonitorImpl.monitorVersionControl(PerfDebugMonitorImpl.java:206)
2026.09.23 00:25:21.069 15720 15720 Warn System.err 	at android.os.perfdebug.PerfDebugMonitorImpl.prepareMonitor(PerfDebugMonitorImpl.java:187)
2026.09.23 00:25:21.069 15720 15720 Warn System.err 	at android.app.ActivityThread.main(ActivityThread.java:8468)
2026.09.23 00:25:21.070 15720 15720 Warn System.err 	at java.lang.reflect.Method.invoke(Native Method)
2026.09.23 00:25:21.070 15720 15720 Warn System.err 	at com.android.internal.os.RuntimeInit$MethodAndArgsCaller.run(RuntimeInit.java:561)
2026.09.23 00:25:21.070 15720 15720 Warn System.err 	at com.android.internal.os.ZygoteInit.main(ZygoteInit.java:954)
2026.09.23 00:25:21.071 15720 15720 Info MessageMonitor Load libmiui_runtime
2026.09.23 00:25:21.113 15720 15720 Debug CompatibilityChangeReporter Compat change id reported: 171979766; UID 10794; state: ENABLED
2026.09.23 00:25:21.220 15720 15720 Debug nativeloader Configuring clns-4 for other apk /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk. target_sdk_version=36, uses_libraries=, library_path=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64:/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk!/lib/arm64-v8a, permitted_path=/data:/mnt/expand:/data/user/0/com.vertoker.BulletHero
2026.09.23 00:25:21.233 15720 15720 Debug nativeloader Load libframework-connectivity-jni.so using APEX ns com_android_tethering for caller /apex/com.android.tethering/javalib/framework-connectivity.jar: ok
2026.09.23 00:25:21.236 15720 15720 Info Perf Connecting to perf service.
2026.09.23 00:25:21.247 15720 15720 Verbose GraphicsEnvironment ANGLE Developer option for 'com.vertoker.BulletHero' set to: 'default'
2026.09.23 00:25:21.248 15720 15720 Verbose GraphicsEnvironment ANGLE GameManagerService for com.vertoker.BulletHero: false
2026.09.23 00:25:21.249 15720 15720 Verbose GraphicsEnvironment App is not on the allowlist for updatable production driver.
2026.09.23 00:25:21.271 15720 15720 Info ForceDarkHelperStubImpl initialize for com.vertoker.BulletHero , ForceDarkAppConfig: null
2026.09.23 00:25:21.274 15720 15720 Debug nativeloader Load libforcedarkimpl.so using system ns (caller=/system_ext/framework/miui-framework.jar): ok
2026.09.23 00:25:21.274 15720 15720 Debug oker.BulletHero JNI_OnLoad success
2026.09.23 00:25:21.275 15720 15720 Info MiuiForceDarkConfig setConfig density:2.750000, mainRule:0, secondaryRule:0, tertiaryRule:0
2026.09.23 00:25:21.281 15720 15720 Debug NetworkSecurityConfig No Network Security Config specified, using platform default
2026.09.23 00:25:21.282 15720 15720 Debug NetworkSecurityConfig No Network Security Config specified, using platform default
2026.09.23 00:25:21.323 15720 15720 Debug nativeloader Load /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64/libgame.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk!classes2.dex): ok
2026.09.23 00:25:21.323 15720 15720 Debug GameActivity GameActivity_register
2026.09.23 00:25:21.339 15720 15720 Debug AppCompatDelegate Checking for metadata for AppLocalesMetadataHolderService : Service not found
2026.09.23 00:25:21.389 15720 15720 Debug gti.InputConnection InputConnection created
2026.09.23 00:25:21.390 15720 15720 Debug gti.InputConnection setEditorInfo
2026.09.23 00:25:21.400 15720 15720 Debug IS_CTS_MODE false
2026.09.23 00:25:21.400 15720 15720 Debug MULTI_WINDOW_ENABLED false
2026.09.23 00:25:21.405 15720 15720 Debug DecorView[] getWindowModeFromSystem  windowmode is 1
2026.09.23 00:25:21.440 15720 15720 Info oker.BulletHero hiddenapi: Accessing hidden method Landroid/view/View;->computeFitSystemWindows(Landroid/graphics/Rect;Landroid/graphics/Rect;)Z (runtime_flags=0, domain=platform, api=unsupported) from Landroidx/appcompat/widget/ViewUtils; (domain=app, TargetSdkVersion=36) using reflection: allowed
2026.09.23 00:25:21.441 15720 15720 Info oker.BulletHero hiddenapi: Accessing hidden method Landroid/view/ViewGroup;->makeOptionalFitsSystemWindows()V (runtime_flags=0, domain=platform, api=unsupported) from Landroidx/appcompat/widget/ViewUtils; (domain=app, TargetSdkVersion=36) using reflection: allowed
2026.09.23 00:25:21.483 15720 15720 Debug nativeloader Load /data/data/com.vertoker.BulletHero/pram-shadow-files/lib/libmain.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:21.473 15720 15720 Warn oker.BulletHero type=1400 audit(0.0:1722732): avc: granted { execute } for path="/data/data/com.vertoker.BulletHero/pram-shadow-files/lib/libmain.so" dev="dm-41" ino=1175481 scontext=u:r:untrusted_app:s0:c26,c259,c512,c768 tcontext=u:object_r:app_data_file:s0:c26,c259,c512,c768 tclass=file app=com.vertoker.BulletHero
2026.09.23 00:25:21.523 15720 15720 Warn oker.BulletHero type=1400 audit(0.0:1722734): avc: granted { execute } for path="/data/data/com.vertoker.BulletHero/pram-shadow-files/lib/libil2cpp.so" dev="dm-41" ino=1359616 scontext=u:r:untrusted_app:s0:c26,c259,c512,c768 tcontext=u:object_r:app_data_file:s0:c26,c259,c512,c768 tclass=file app=com.vertoker.BulletHero
2026.09.23 00:25:21.548 15720 15720 Info IL2CPP JNI_OnLoad
2026.09.23 00:25:21.548 15720 15720 Verbose Unity Context Type: GameActivity
2026.09.23 00:25:21.551 15720 15720 Debug Unity CommandLine:  
2026.09.23 00:25:21.572 15720 15720 Warn AidlConversion aidl2legacy_AudioChannelLayout_audio_channel_mask_t: no legacy output audio_channel_mask_t found for AudioChannelLayout{layoutMask: 16}
2026.09.23 00:25:21.606 15720 15720 Warn OnBackInvokedCallback OnBackInvokedCallback is not enabled for the application.
2026.09.23 00:25:21.606 15720 15720 Warn OnBackInvokedCallback Set 'android:enableOnBackInvokedCallback="true"' in the application manifest.
2026.09.23 00:25:21.611 15720 15720 Info GameActivity Looking for library libgame.so
2026.09.23 00:25:21.611 15720 15720 Info GameActivity Found library libgame.so. Loading...
2026.09.23 00:25:21.618 15720 15720 Debug GameActivity SDK version: 33
2026.09.23 00:25:21.619 15720 15770 Info Unity UnityApplication::CreateInstance
2026.09.23 00:25:21.619 15720 15770 Info Unity GameActivity Package Version '4.4.0'
2026.09.23 00:25:21.643 15720 15720 Warn oker.BulletHero type=1400 audit(0.0:1722736): avc: denied { read } for name="u:object_r:vendor_displayfeature_prop:s0" dev="tmpfs" ino=10164 scontext=u:r:untrusted_app:s0:c26,c259,c512,c768 tcontext=u:object_r:vendor_displayfeature_prop:s0 tclass=file permissive=0 app=com.vertoker.BulletHero
2026.09.23 00:25:21.645 15720 15720 Warn libc Access denied finding property "ro.vendor.df.effect.conflict"
2026.09.23 00:25:21.661 15720 15720 Info Unity resumeUnity
2026.09.23 00:25:21.663 15720 15770 Info Unity Starting Game Loop
2026.09.23 00:25:21.670 15720 15770 Info Unity Handle cmd APP_CMD_START(11)
2026.09.23 00:25:21.672 15720 15720 Info Unity onResume
2026.09.23 00:25:21.683 15720 15770 Info Unity Handle cmd APP_CMD_RESUME(12)
0001.01.01 00:00:00.000 -1 -1 Info  --------- beginning of system
2026.09.23 00:25:21.735 15720 15720 Debug ForceDarkHelperStubImpl com.vertoker.BulletHero force enable hardware acceleration
2026.09.23 00:25:21.783 15720 15720 Info ForceDarkHelperStubImpl setViewRootImplForceDark: false for com.unity3d.player.UnityPlayerGameActivity@16585b9, reason: AppDarkModeEnable
2026.09.23 00:25:21.835 15720 15720 Warn Looper PerfMonitor looperActivity : package=com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity time=0ms latency=722ms running=0ms  procState=-1  historyMsgCount=2 (msgIndex=2 wall=529ms seq=4 running=255ms runnable=102ms io=19ms late=194ms h=android.app.ActivityThread$H w=159)
2026.09.23 00:25:21.841 15720 15720 Debug FramePredict FramePredict init: false
2026.09.23 00:25:21.849 15720 15720 Verbose GameActivity onImeInsetsChanged from Text Listener
2026.09.23 00:25:21.850 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_INSETS_CHANGED(17)
2026.09.23 00:25:21.907 15720 15720 Info ForceDarkHelperStubImpl setViewRootImplForceDark: false for com.unity3d.player.UnityPlayerGameActivity@16585b9, reason: AppDarkModeEnable
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 QUALCOMM build                   : 9b824c0bed, I6c7bff0fbd
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 Build Date                       : 10/09/21
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 OpenGL ES Shader Compiler Version: EV031.32.02.15
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 Local Branch                     :
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 Remote Branch                    :
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 Remote Branch                    :
2026.09.23 00:25:21.908 15720 15774 Info AdrenoGLES-0 Reconstruct Branch               :
2026.09.23 00:25:21.909 15720 15774 Info AdrenoGLES-0 Build Config                     : S P 10.0.7 AArch64
2026.09.23 00:25:21.909 15720 15774 Info AdrenoGLES-0 Driver Path                      : /vendor/lib64/egl/libGLESv2_adreno.so
2026.09.23 00:25:21.909 15720 15770 Info Unity Handle cmd APP_CMD_CONTENT_RECT_CHANGED(5)
2026.09.23 00:25:21.921 15720 15774 Info AdrenoGLES-0 PFP: 0x016ee190, ME: 0x00000000
2026.09.23 00:25:21.932 15720 15774 Warn libc Access denied finding property "vendor.migl.debug"
2026.09.23 00:25:21.936 15720 15774 Error libEGL pre_cache appList: com.android.contacts,com.android.mms,com.android.settings,com.android.thememanager,com.mi.android.globalFileexplorer,com.miui.gallery,com.miui.notes,com.miui.securitycenter,com.miui.calculator,com.miui.videoplayer,com.miui.weather2,com.xiaomi.calendar
2026.09.23 00:25:21.939 15720 15720 Debug VRI[UnityPlayerGameActivity] vri.reportNextDraw android.view.ViewRootImpl.performTraversals:4013 android.view.ViewRootImpl.doTraversal:2725 android.view.ViewRootImpl$TraversalRunnable.run:9812 android.view.Choreographer$CallbackRecord.run:1505 android.view.Choreographer$CallbackRecord.run:1513
2026.09.23 00:25:21.941 15720 15720 Debug SurfaceView UPDATE null, mIsCastMode = false
2026.09.23 00:25:21.957 15720 15770 Info Unity Handle cmd APP_CMD_INIT_WINDOW(1)
2026.09.23 00:25:21.961 15720 15720 Debug VRI[UnityPlayerGameActivity] vri.Setup new sync id=0 syncSeqId=0
2026.09.23 00:25:21.961 15720 15720 Error SurfaceSyncer Failed to find sync for id=0
2026.09.23 00:25:21.975 15720 15770 Info Unity MemoryManager: Using 'Dynamic Heap' Allocator.
2026.09.23 00:25:21.975 15720 15770 Info Unity Mimalloc is enabled and will override the Dynamic Heap and Dual Thread (Main and MainThread) allocators.
2026.09.23 00:25:21.975 15720 15770 Debug Unity [UnityMemory] Configuration Parameters - Can be set up in boot.config
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-audio-worker=65536"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-preload-manager=262144"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-remapper-allocator-initial-capacity=32768"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-nav-mesh-worker=65536"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-cloud-worker=32768"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-gfx=262144"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-allocator-temp-initial-block-size-main=262144"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-allocator-temp-initial-block-size-worker=262144"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-background-worker=32768"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-job-worker=262144"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-bucket-allocator-granularity=16"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-bucket-allocator-bucket-count=8"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-bucket-allocator-block-size=4194304"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-bucket-allocator-block-count=1"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-main-allocator-block-size=16777216"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-thread-allocator-block-size=16777216"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-main-allocator-mimalloc-enabled=1"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-gfx-main-allocator-block-size=16777216"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-gfx-thread-allocator-block-size=16777216"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-cache-allocator-block-size=4194304"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-typetree-allocator-block-size=2097152"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-bucket-allocator-granularity=16"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-bucket-allocator-bucket-count=8"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-bucket-allocator-block-size=4194304"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-bucket-allocator-block-count=1"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-allocator-block-size=16777216"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-profiler-editor-allocator-block-size=1048576"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-temp-allocator-size-main=4194304"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-job-temp-allocator-block-size=2097152"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-job-temp-allocator-block-size-background=1048576"
2026.09.23 00:25:21.975 15720 15770 Debug Unity     "memorysetup-job-temp-allocator-reduction-small-platforms=262144"
2026.09.23 00:25:21.979 15720 15774 Debug oker.BulletHero MiuiProcessManagerServiceStub setSchedFifo
2026.09.23 00:25:21.979 15720 15774 Info MiuiProcessManagerImpl setSchedFifo pid:15720, mode:3
2026.09.23 00:25:21.992 15720 15774 Error libboost fail to open file: No such file or directory
2026.09.23 00:25:21.992 15720 15774 Error libboost fail to open node: No such file or directory
2026.09.23 00:25:21.996 15720 15770 Debug Unity Enabling Unity systrace
2026.09.23 00:25:21.996 15720 15770 Debug Unity Starting Unity systrace
2026.09.23 00:25:22.004 15720 15774 Error perf_hint Session creation failed, mPreferredRateNanos: -1
2026.09.23 00:25:22.005 15720 15720 Debug VRI[UnityPlayerGameActivity] vri.reportDrawFinished syncSeqId=0 android.view.ViewRootImpl.lambda$createSyncIfNeeded$4$android-view-ViewRootImpl:4081 android.view.ViewRootImpl$$ExternalSyntheticLambda2.run:6 android.os.Handler.handleCallback:942 android.os.Handler.dispatchMessage:99 android.os.Looper.loopOnce:211
2026.09.23 00:25:22.006 15720 15720 Debug SurfaceView UPDATE Surface(name=SurfaceView[com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity])/@0x4e642ca, mIsProjectionMode = false
2026.09.23 00:25:22.021 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -2, quality: -1
2026.09.23 00:25:22.034 15720 15770 Debug Unity [VFS] Mount /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk
2026.09.23 00:25:22.041 15720 15720 Info Unity windowFocusChanged: true
2026.09.23 00:25:22.042 15720 15720 Debug DecorView[] onWindowFocusChanged hasWindowFocus true
2026.09.23 00:25:22.043 15720 15770 Error Unity java.lang.ClassNotFoundException: Didn't find class "com.google.android.play.core.assetpacks.AssetPackManager" on path: DexPathList[[zip file "/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk"],nativeLibraryDirectories=[/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64, /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk!/lib/arm64-v8a, /system/lib64, /system_ext/lib64]]
2026.09.23 00:25:22.043 15720 15770 Debug Unity Loading player data from /data/data/com.vertoker.BulletHero/pram-shadow-files/assets/bin/Data/data.unity3d
2026.09.23 00:25:22.052 15720 15720 Info HandWritingStubImpl refreshLastKeyboardType: 1
2026.09.23 00:25:22.052 15720 15720 Info HandWritingStubImpl getCurrentKeyboardType: 1
2026.09.23 00:25:22.083 15720 15770 Info Unity SystemInfo CPU = ARM64 FP ASIMD AES, Cores = 8, Memory = 7566mb
2026.09.23 00:25:22.083 15720 15770 Info Unity SystemInfo ARM big.LITTLE configuration: 2 big (mask: 0xc0), 6 little (mask: 0x3f)
2026.09.23 00:25:22.085 15720 15770 Info Unity ApplicationInfo 'com.vertoker.BulletHero', Version '0.14.1', Min API Level '26', Target API Level '36'
2026.09.23 00:25:22.085 15720 15770 Info Unity Built from '6000.6/respin/6000.6.0f1-fa21a270ab12' branch, Version '6000.6.0f1 (f7f8ed4d1e24)', Build type 'Development', Scripting Backend 'il2cpp', CPU 'arm64-v8a', Stripping 'Enabled'
2026.09.23 00:25:22.085 15720 15770 Info Unity Device Model 'Xiaomi 2209116AG', OS 'Android OS 13 (API 33)'
2026.09.23 00:25:22.086 15720 15770 Debug Unity Determine if il2cpp resources need to be extracted:
2026.09.23 00:25:22.089 15720 15720 Info HandWritingStubImpl getCurrentKeyboardType: 1
2026.09.23 00:25:22.089 15720 15770 Debug Unity     Guid in '/storage/emulated/0/Android/data/com.vertoker.BulletHero/files/il2cpp/unity.ver' is invalid, expected '9bf4b972-7435-4305-9928-ffc58f8e5994' was '21d76c7d-2153-4ea0-9ae6-5eb9f476f0fe'
2026.09.23 00:25:22.090 15720 15770 Debug Unity     Extracting il2cpp resources
2026.09.23 00:25:22.114 15720 15720 Verbose GameActivity onImeInsetsChanged from Text Listener
2026.09.23 00:25:22.432 15720 15720 Verbose GameActivity onImeInsetsChanged from Text Listener
2026.09.23 00:25:22.752 15720 15720 Verbose GameActivity onImeInsetsChanged from Text Listener
2026.09.23 00:25:22.848 15720 15770 Debug Unity Remaining time:29s
2026.09.23 00:25:22.848 15720 15770 Debug Unity Found 2 interfaces on host :
2026.09.23 00:25:22.848 15720 15770 Debug Unity  0) 12.90.163.107
2026.09.23 00:25:22.848 15720 15770 Debug Unity  1) 192.168.1.56
2026.09.23 00:25:22.848 15720 15770 Debug Unity
2026.09.23 00:25:22.849 15720 15770 Debug Unity Player connection [528677321776]  Target information:
2026.09.23 00:25:22.849 15720 15770 Debug Unity
2026.09.23 00:25:22.849 15720 15770 Debug Unity Player connection [528677321776]  * "[IP] 12.90.163.107 [Port] 55000 [Flags] 19 [Guid] 908965929 [EditorId] 4140203773 [Version] 1048832 [Id] AndroidPlayer(11,Xiaomi_2209116AG@192.168.1.56) [Debug] 0 [PackageName] AndroidPlayer [ProjectName] Bullet Hero"
2026.09.23 00:25:22.849 15720 15770 Debug Unity
2026.09.23 00:25:22.849 15720 15770 Debug Unity Player connection [528677321776]  * "[IP] 192.168.1.56 [Port] 55000 [Flags] 19 [Guid] 908965929 [EditorId] 4140203773 [Version] 1048832 [Id] AndroidPlayer(11,Xiaomi_2209116AG@192.168.1.56) [Debug] 0 [PackageName] AndroidPlayer [ProjectName] Bullet Hero"
2026.09.23 00:25:22.849 15720 15770 Debug Unity
2026.09.23 00:25:22.849 15720 15770 Debug Unity Player connection [528677321776] Started UDP target info broadcast (1) on [225.0.0.222:54997].
2026.09.23 00:25:22.849 15720 15770 Debug Unity
2026.09.23 00:25:22.849 15720 15770 Debug Unity Player connection [528677321776] Starting connection attempt to host, will retry for 10 seconds.
2026.09.23 00:25:23.399 15720 15727 Info oker.BulletHero Compiler allocated 4936KB to compile void android.view.ViewRootImpl.performTraversals()
2026.09.23 00:25:23.562 15720 15770 Debug Unity Player connection [528677321776] Successfully connected to host after 0 seconds.
2026.09.23 00:25:24.259 15720 15770 Debug Unity CodeReloadManager initialized
2026.09.23 00:25:24.259 15720 15770 Debug Unity InitializeScriptEngine OK (0x7c27182ec0)
2026.09.23 00:25:24.259 15720 15770 Debug Unity [EGL] Attaching window :0xb400007b884d5010
2026.09.23 00:25:24.273 15720 15770 Debug Unity Input System module state changed to: Initialized.
2026.09.23 00:25:24.278 15720 15770 Debug Unity [Physics::Module] Initialized fallback backend.
2026.09.23 00:25:24.278 15720 15770 Debug Unity [Physics::Module] Id: 0xdecafbad
2026.09.23 00:25:24.285 15720 15720 Verbose GameActivity onImeInsetsChanged from Text Listener
2026.09.23 00:25:24.294 15720 15770 Debug nativeloader Load liblibAndroidHWCP.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "liblibAndroidHWCP.so" not found
2026.09.23 00:25:24.301 15720 15770 Debug nativeloader Load /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64/libAndroidHWCP.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:24.302 15720 15770 Debug Unity SystemMetrics: Mali GPU device 0 is missing
2026.09.23 00:25:24.302 15720 15770 Debug Unity PlayerInitEngineNoGraphics OK
2026.09.23 00:25:24.302 15720 15770 Info Unity Company Name: vertoker
2026.09.23 00:25:24.302 15720 15770 Info Unity Product Name: Bullet Hero
2026.09.23 00:25:24.302 15720 15770 Debug Unity AndroidGraphics::Startup window =  0xb400007b884d5010
2026.09.23 00:25:24.302 15720 15770 Debug Unity [EGL] Attaching window :0xb400007b884d5010
2026.09.23 00:25:24.305 15720 15770 Debug Unity GfxDevice: creating device client; kGfxThreadingModeThreaded
2026.09.23 00:25:24.305 15720 15770 Error HardwareProfiles Status: Not active
2026.09.23 00:25:24.310 15720 15770 Debug vulkan searching for layers in '/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64'
2026.09.23 00:25:24.311 15720 15770 Debug vulkan searching for layers in '/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk!/lib/arm64-v8a'
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: count=12
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_debug_report [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_swapchain_colorspace [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_GOOGLE_surfaceless_query [enabled=0, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_android_surface [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_device_group_creation [enabled=0, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_fence_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_memory_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_semaphore_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_get_physical_device_properties2 [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_get_surface_capabilities2 [enabled=0, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_surface [enabled=1, external=0]
2026.09.23 00:25:24.311 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_surface_protected_capabilities [enabled=0, external=0]
2026.09.23 00:25:24.316 15720 15770 Info AdrenoVK-0 ===== BEGIN DUMP OF OVERRIDDEN SETTINGS =====
2026.09.23 00:25:24.316 15720 15770 Info AdrenoVK-0 ===== END DUMP OF OVERRIDDEN SETTINGS =====
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 QUALCOMM build          : 9b824c0bed, I6c7bff0fbd
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Build Date              : 10/09/21
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Shader Compiler Version : EV031.32.02.15
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Local Branch            :
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Remote Branch           :
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Remote Branch           :
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Reconstruct Branch      :
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Build Config            : S P 10.0.7 AArch64
2026.09.23 00:25:24.317 15720 15770 Info AdrenoVK-0 Driver Path             : /vendor/lib64/hw/vulkan.adreno.so
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] SelectPhysicalDevice requestedDeviceIndex=-1 xrDevice=0x0
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] Physical Device 0xb400007b7394e660 [0]: "Adreno (TM) 618" deviceType=1 vendorID=5143 deviceID=6010800
2026.09.23 00:25:24.324 15720 15770 Debug Unity [VULKAN] Android Device Info:
2026.09.23 00:25:24.324 15720 15770 Debug Unity {"Vendor": "Qualcomm","Device Name": "Adreno (TM) 618","Brand": "Redmi","Product Name": "sweet_global2","Android OS Version": "13","Vulkan API Version": "Variant: 0 major.minor.patch:1.1.128","Driver Version": "2149539840"}
2026.09.23 00:25:24.324 15720 15770 Debug Unity Vulkan detection: 2
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: count=12
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_debug_report [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_swapchain_colorspace [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_GOOGLE_surfaceless_query [enabled=0, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_android_surface [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_device_group_creation [enabled=0, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_fence_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_memory_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_semaphore_capabilities [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_get_physical_device_properties2 [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_get_surface_capabilities2 [enabled=0, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_surface [enabled=1, external=0]
2026.09.23 00:25:24.324 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_surface_protected_capabilities [enabled=0, external=0]
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 QUALCOMM build          : 9b824c0bed, I6c7bff0fbd
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Build Date              : 10/09/21
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Shader Compiler Version : EV031.32.02.15
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Local Branch            :
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Remote Branch           :
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Remote Branch           :
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Reconstruct Branch      :
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Build Config            : S P 10.0.7 AArch64
2026.09.23 00:25:24.327 15720 15770 Info AdrenoVK-0 Driver Path             : /vendor/lib64/hw/vulkan.adreno.so
2026.09.23 00:25:24.329 15720 15770 Debug Unity [Vulkan init] SelectPhysicalDevice requestedDeviceIndex=-1 xrDevice=0x0
2026.09.23 00:25:24.329 15720 15770 Debug Unity [Vulkan init] Physical Device 0xb400007b886d8650 [0]: "Adreno (TM) 618" deviceType=1 vendorID=5143 deviceID=6010800
2026.09.23 00:25:24.330 15720 15770 Debug Unity [Vulkan init] Selected physical device 0xb400007b886d8650
2026.09.23 00:25:24.330 15720 15770 Debug Unity [Vulkan init] Graphics queue count=1
2026.09.23 00:25:24.331 15720 15770 Debug nativeloader Load liblibswappywrapper.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "liblibswappywrapper.so" not found
2026.09.23 00:25:24.332 15720 15770 Debug nativeloader Load /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64/libswappywrapper.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:24.333 15720 15770 Info SwappyWrapper SwappyWrapperInit() succeeded. Build: Tue Sep 22 23:24:44 2026
2026.09.23 00:25:24.333 15720 15770 Debug Unity SwappyWrapper: InitSwappyWrapper() succeeded.
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: count=56
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_ANDROID_external_memory_android_hardware_buffer [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_device_memory_report [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_global_priority [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_hdr_metadata [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_host_query_reset [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_index_type_uint8 [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_line_rasterization [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_pipeline_creation_cache_control [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_pipeline_creation_feedback [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_queue_family_foreign [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_sampler_filter_minmax [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_scalar_block_layout [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_separate_stencil_usage [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_subgroup_size_control [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_texture_compression_astc_hdr [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_EXT_vertex_attribute_divisor [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_GOOGLE_display_timing [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_bind_memory2 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_buffer_device_address [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_create_renderpass2 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_dedicated_allocation [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_descriptor_update_template [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_device_group [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_draw_indirect_count [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_driver_properties [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_fence [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_fence_fd [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_memory [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_memory_fd [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_semaphore [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_external_semaphore_fd [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_get_memory_requirements2 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_image_format_list [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_incremental_present [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_maintenance1 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_maintenance2 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_maintenance3 [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_multiview [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_push_descriptor [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_relaxed_block_layout [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_sampler_mirror_clamp_to_edge [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_sampler_ycbcr_conversion [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_separate_depth_stencil_layouts [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_shader_draw_parameters [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_shader_float16_int8 [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_shader_float_controls [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_shader_subgroup_extended_types [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_shared_presentable_image [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_spirv_1_4 [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_storage_buffer_storage_class [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_swapchain [enabled=1, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_uniform_buffer_standard_layout [enabled=0, external=0]
2026.09.23 00:25:24.334 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_variable_pointers [enabled=0, external=0]
2026.09.23 00:25:24.335 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_KHR_vulkan_memory_model [enabled=0, external=0]
2026.09.23 00:25:24.335 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_QCOM_render_pass_shader_resolve [enabled=1, external=0]
2026.09.23 00:25:24.335 15720 15770 Debug Unity [Vulkan init] extensions: name=VK_QCOM_render_pass_store_ops [enabled=1, external=0]
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan API version 1.1.0 (1.1.128 supported by driver, 1.1.0 requested)
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan vendor=[Qualcomm] id=[5143]
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan renderer=[Adreno (TM) 618] id=[6010800]
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan device type 1
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan driverversion=[512.502.0 (0x801f6000)] uint=[-2145427456]
2026.09.23 00:25:24.342 15720 15770 Debug Unity Vulkan driverLibraryString=[Qualcomm Technologies Inc. Adreno Vulkan Driver (8), Driver Build: 9b824c0bed, I6c7bff0fbd, 1633761551
2026.09.23 00:25:24.342 15720 15770 Debug Unity Date: 10/09/21
2026.09.23 00:25:24.342 15720 15770 Debug Unity Compiler Version: EV031.32.02.15
2026.09.23 00:25:24.342 15720 15770 Debug Unity Driver Branch:
2026.09.23 00:25:24.342 15720 15770 Debug Unity ]
2026.09.23 00:25:24.342 15720 15770 Debug Unity VK use pretransform: 0
2026.09.23 00:25:24.351 15720 15770 Debug Unity Vulkan PSO: Cache data successfully loaded [size=267255,path=/storage/emulated/0/Android/data/com.vertoker.BulletHero/cache/vulkan_pso_cache.bin]
2026.09.23 00:25:24.355 15720 15770 Debug Unity [EGL] Attaching window :0x0
2026.09.23 00:25:24.355 15720 15770 Debug Unity AndroidDisplayManagerVulkan::AttachWindow(0xb400007b884d5010, 0)
2026.09.23 00:25:24.364 15720 15770 Debug Unity InitializeOrResetSwapChain 2400x1080 hdr=0 samples=0
2026.09.23 00:25:24.367 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:24.367 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:24.367 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:24.367 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:24.367 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:24.367 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:24.367 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:24.367 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:24.367 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:24.367 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:24.368 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:24.368 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:24.368 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:24.368 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:24.383 15720 15770 Error SwappyDisplayManager dalvik.system.InMemoryDexClassLoader[DexPathList[[dex file "InMemoryDexFile[cookie=[0, -5476376616662834336]]"],nativeLibraryDirectories=[/system/lib64, /system_ext/lib64]]] couldn't find "libgame.so"
2026.09.23 00:25:24.384 15720 15973 Info SwappyDisplayManager Starting looper thread
2026.09.23 00:25:24.401 15720 15770 Verbose MediaRouter Selecting route: RouteInfo{ name=╨в╨╡╨╗╨╡╤Д╨╛╨╜, description=null, status=null, category=RouteCategory{ name=╨б╨╕╤Б╤В╨╡╨╝╨░ types=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO  groupable=false }, supportedTypes=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO , presentationDisplay=null }
2026.09.23 00:25:24.401 15720 15770 Info MediaRouter Skip setBluetoothA2dpOn(): types=8388615, isPlaybackActive()=false, BT route=null
2026.09.23 00:25:24.403 15720 15770 Debug Unity AndroidDisplayManagerVulkan::AttachWindow(0xb400007b884d5010, 0)
2026.09.23 00:25:24.404 15720 15770 Debug Unity Initialize engine version: 6000.6.0f1 (f7f8ed4d1e24)
2026.09.23 00:25:24.404 15720 15770 Debug Unity [EntityIdStore] init: VM path (explicit commit), pageSize=4096, blockCount=1048576, entitiesPerBlock=256, slots reserved=4294967296 bytes
2026.09.23 00:25:24.421 15720 15770 Info AAudio AAudioStreamBuilder_openStream() called ----------------------------------------
2026.09.23 00:25:24.421 15720 15770 Info AudioStreamBuilder rate   =  24000, channels  = 2, channelMask = 0x80000003, format   = 5, sharing = SH, dir = OUTPUT
2026.09.23 00:25:24.421 15720 15770 Info AudioStreamBuilder device =      0, sessionId = 0, perfMode = 12, callback: ON with frames = 512
2026.09.23 00:25:24.421 15720 15770 Info AudioStreamBuilder usage  =      0, contentType = 0, inputPreset = 0, allowedCapturePolicy = 0
2026.09.23 00:25:24.421 15720 15770 Info AudioStreamBuilder privacy sensitive = false, opPackageName = (null), attributionTag = (null)
2026.09.23 00:25:24.422 15720 15770 Debug AudioStreamBuilder build() uid=10794 clientName=com.vertoker.BulletHero
2026.09.23 00:25:24.422 15720 15770 Debug AudioStreamBuilder build() MMAP not used because sessionId specified.
2026.09.23 00:25:24.422 15720 15770 Debug oker.BulletHero PlayerBase::PlayerBase()
2026.09.23 00:25:24.424 15720 15770 Debug AudioStreamTrack open(), request notificationFrames = 0, frameCount = 8192
2026.09.23 00:25:24.424 15720 15770 Debug AudioTrack set(sessionId=0), mcallback is 1
2026.09.23 00:25:24.424 15720 15770 Debug AudioTrack set(): streamType -1, sampleRate 24000, format 0x5, channelMask 0x3, frameCount 8192, flags #4, notificationFrames 0, sessionId 0, transferType 1, uid -1, pid -1
2026.09.23 00:25:24.494 15720 15770 Info AudioTrack AudioTrack::setVolume L:1.000000 R:1.000000 and the pakage is com.vertoker.BulletHero
2026.09.23 00:25:24.494 15720 15770 Info AudioTrack AudioTrack::setVolume L:1.000000 R:1.000000
2026.09.23 00:25:24.495 15720 15770 Debug AudioStreamTrack open() flags changed from 0x00000004 to 0x00000000
2026.09.23 00:25:24.495 15720 15770 Debug AudioStreamTrack open() perfMode changed from 12 to 10
2026.09.23 00:25:24.495 15720 15770 Debug AAudioStream setState(s#1) from 0 to 2
2026.09.23 00:25:24.498 15720 15770 Info AAudio AAudioStreamBuilder_openStream() returns 0 = AAUDIO_OK for s#1 ----------------
2026.09.23 00:25:24.498 15720 15770 Debug AAudio AAudioStream_requestStart(s#1) called --------------
2026.09.23 00:25:24.498 15720 15770 Debug AAudioStream setState(s#1) from 2 to 3
2026.09.23 00:25:24.498 15720 15770 Debug AudioTrack start(4357): prior state:STATE_STOPPED
2026.09.23 00:25:24.556 15720 15770 Debug AAudio AAudioStream_requestStart(s#1) returned 0 ---------
2026.09.23 00:25:24.558 15720 15732 Debug AudioStreamLegacy onAudioDeviceUpdate(deviceId = 3)
2026.09.23 00:25:24.560 15720 15720 Debug MediaRouter onRestoreRoute() : route=RouteInfo{ name=╨в╨╡╨╗╨╡╤Д╨╛╨╜, description=null, status=null, category=RouteCategory{ name=╨б╨╕╤Б╤В╨╡╨╝╨░ types=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO  groupable=false }, supportedTypes=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO , presentationDisplay=null }
2026.09.23 00:25:24.561 15720 15720 Verbose MediaRouter Selecting route: RouteInfo{ name=╨в╨╡╨╗╨╡╤Д╨╛╨╜, description=null, status=null, category=RouteCategory{ name=╨б╨╕╤Б╤В╨╡╨╝╨░ types=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO  groupable=false }, supportedTypes=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO , presentationDisplay=null }
2026.09.23 00:25:24.856 15720 15975 Debug AAudioStream setState(s#1) from 3 to 4
2026.09.23 00:25:24.886 15720 15770 Info IL2CPP Locale ru-RU
2026.09.23 00:25:25.170 15720 15770 Debug Unity PlayerInitEngineGraphics OK
2026.09.23 00:25:25.198 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: -1, quality: 0
2026.09.23 00:25:25.199 15720 15770 Info Unity     HasWindow = 1, HasFocus = 0
2026.09.23 00:25:25.199 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_RESIZED(3)
2026.09.23 00:25:25.199 15720 15770 Debug Unity NativeWindow resized 2400x1080
2026.09.23 00:25:25.200 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_REDRAW_NEEDED(4)
2026.09.23 00:25:25.200 15720 15770 Info Unity Handle cmd APP_CMD_GAINED_FOCUS(7)
2026.09.23 00:25:25.200 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_INSETS_CHANGED(17)
2026.09.23 00:25:25.201 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_INSETS_CHANGED(17)
2026.09.23 00:25:25.201 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_INSETS_CHANGED(17)
2026.09.23 00:25:25.201 15720 15770 Info Unity Handle cmd APP_CMD_LOW_MEMORY(10)
2026.09.23 00:25:25.201 15720 15770 Info Unity Handle cmd APP_CMD_WINDOW_INSETS_CHANGED(17)
2026.09.23 00:25:25.203 15720 15770 Debug Unity InitializeOrResetSwapChain 2400x1080 hdr=0 samples=0
2026.09.23 00:25:25.211 15720 15973 Info SwappyDisplayManager Terminating looper thread
2026.09.23 00:25:25.212 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:25.212 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:25.212 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:25.212 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:25.212 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:25.212 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:25.212 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:25.212 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:25.212 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:25.212 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:25.212 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:25.212 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:25.213 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:25.213 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:25.230 15720 15770 Error SwappyDisplayManager dalvik.system.InMemoryDexClassLoader[DexPathList[[dex file "InMemoryDexFile[cookie=[0, -5476376616662830080]]"],nativeLibraryDirectories=[/system/lib64, /system_ext/lib64]]] couldn't find "libgame.so"
2026.09.23 00:25:25.231 15720 15994 Info SwappyDisplayManager Starting looper thread
2026.09.23 00:25:25.278 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:25.564 15720 15975 Debug AudioTrack [audioTrackData][mute] 1s(f:0 m:1007 s:0 k:1007 cm:1007 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:25.859 15720 15770 Debug nativeloader Load /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64/libunitext_native.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:25.882 15720 15720 Debug GameActivity ************** mainWorkCallback *********
2026.09.23 00:25:25.882 15720 15720 Debug gti.InputConnection setSoftKeyboardActive, active: false
2026.09.23 00:25:25.885 15720 15770 Debug Unity UnloadTime: 0.852709 ms
2026.09.23 00:25:25.886 15720 15720 Info HandWritingStubImpl getCurrentKeyboardType: 1
2026.09.23 00:25:25.997 15720 15770 Debug nativeloader Load lib_burst_generated.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "lib_burst_generated.so" not found
2026.09.23 00:25:25.998 15720 15770 Debug nativeloader Load liblib_burst_0_0.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "liblib_burst_0_0.so" not found
2026.09.23 00:25:26.009 15720 15770 Debug Unity Failed to load native plugin: Unable to lookup library path for '_burst_0_0'.
2026.09.23 00:25:26.010 15720 15770 Debug nativeloader Load lib_burst_0_0.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "lib_burst_0_0.so" not found
2026.09.23 00:25:26.537 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:26.551 15720 15770 Info Unity SystemMetricsMali: Initialization failed
2026.09.23 00:25:26.551 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:26.551 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:26.551 15720 15770 Info Unity
2026.09.23 00:25:26.554 15720 15770 Debug Unity Using NDK Choreographer.
2026.09.23 00:25:26.584 15720 15975 Debug AudioTrack [audioTrackData][mute] 2s(f:0 m:2027 s:0 k:2027 cm:2027 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:26.607 15720 15770 Debug Unity Stopping Unity systrace
2026.09.23 00:25:26.614 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:26.617 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:26.711 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:26.783 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:26.804 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:26.811 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:27.575 15720 15975 Debug AudioTrack [audioTrackData][mute] 3s(f:0 m:3018 s:0 k:3018 cm:3018 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:28.380 15720 15770 Warn Unity Shader 'Hidden/Universal Render Pipeline/LensFlareScreenSpace' is not supported or has been stripped from the build (in 'LensFlareScreenSpace'). PostProcessing render passes will not execute.
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.PostProcessUtils:LoadShader(Shader, String, LogType) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/PostProcessUtils.cs:28)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.LensFlareScreenSpacePostProcessPass:.ctor(Shader) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Passes/PostProcess/LensFlareScreenSpacePostProcessPass.cs:22)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.PostProcess:.ctor(PostProcessData) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/PostProcess.cs:66)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderer:.ctor(UniversalRendererData) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/UniversalRenderer.cs:427)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRendererData:Create() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/UniversalRendererData.cs:166)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset:CreateRenderers() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Data/UniversalRenderPipelineAsset.cs:862)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset:CreatePipeline() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Data/UniversalRenderPipelineAsset.cs:809)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineAsset:InternalCreatePipeline() (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineAsset.cs:15)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineManager:TryPrepareRenderPipeline(RenderPipelineAsset) (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineManager.cs:172)
2026.09.23 00:25:28.380 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineManager:DoRenderLoop_Internal(RenderPipelineAsset, IntPtr, Object) (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineManager.cs:146)
2026.09.23 00:25:28.380 15720 15770 Warn Unity
2026.09.23 00:25:28.381 15720 15770 Warn Unity Shader 'Hidden/Universal Render Pipeline/LensFlareDataDriven' is not supported or has been stripped from the build (in 'LensFlareDataDriven'). PostProcessing render passes will not execute.
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.PostProcessUtils:LoadShader(Shader, String, LogType) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/PostProcessUtils.cs:28)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.LensFlareDataDrivenPostProcessPass:.ctor(Shader) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Passes/PostProcess/LensFlareDataDrivenPostProcessPass.cs:19)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.PostProcess:.ctor(PostProcessData) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/PostProcess.cs:67)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderer:.ctor(UniversalRendererData) (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/UniversalRenderer.cs:427)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRendererData:Create() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/UniversalRendererData.cs:166)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset:CreateRenderers() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Data/UniversalRenderPipelineAsset.cs:862)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset:CreatePipeline() (at ./Library/PackageCache/com.unity.render-pipelines.universal@8457e85b8184/Runtime/Data/UniversalRenderPipelineAsset.cs:809)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineAsset:InternalCreatePipeline() (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineAsset.cs:15)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineManager:TryPrepareRenderPipeline(RenderPipelineAsset) (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineManager.cs:172)
2026.09.23 00:25:28.381 15720 15770 Warn Unity UnityEngine.Rendering.RenderPipelineManager:DoRenderLoop_Internal(RenderPipelineAsset, IntPtr, Object) (at /home/bokken/build/output/unity/unity/Runtime/Export/RenderPipeline/RenderPipelineManager.cs:146)
2026.09.23 00:25:28.381 15720 15770 Warn Unity
2026.09.23 00:25:28.574 15720 15975 Debug AudioTrack [audioTrackData][mute] 4s(f:12 m:4006 s:0 k:281 cm:281 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:28.678 15720 15770 Debug nativeloader Load /system/lib64/libandroid.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:28.944 15720 15770 Debug nativeloader Load liblibc.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): dlopen failed: library "liblibc.so" not found
2026.09.23 00:25:28.946 15720 15770 Debug nativeloader Load /system/lib64/libc.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:29.423 15720 15770 Info Unity [SafeAreaService]: screen 2400x1080, safe area (x:93.00, y:0.00, width:2307.00, height:1080.00), panel 2133,333x960, insets (82,66666, 12, 12, 12), 13 inset, 18 bleed
2026.09.23 00:25:29.423 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.423 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.423 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.423 15720 15770 Info Unity BH.Services.Root.Services.Binding:ReportFirstApply(Vector2, Vector2, SafeAreaInsets, Boolean, Int32, Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/SafeAreaService.cs:278)
2026.09.23 00:25:29.423 15720 15770 Info Unity BH.Services.Root.Services.RootViewsService:Initialize() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootViewsService.cs:43)
2026.09.23 00:25:29.423 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.423 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.423 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:220)
2026.09.23 00:25:29.423 15720 15770 Info Unity BH.Services.Root.<BuildWhenPanelReady>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootScope.cs:144)
2026.09.23 00:25:29.423 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.423 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:25:29.423 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:29.423 15720 15770 Info Unity
2026.09.23 00:25:29.575 15720 15770 Info Unity [AntiAliasingApplier]: Set MSAA samples: 2
2026.09.23 00:25:29.575 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.575 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.575 15720 15770 Info Unity BH.Services.Root.Services.AntiAliasingApplier:ApplyMsaa(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/AntiAliasingApplier.cs:102)
2026.09.23 00:25:29.575 15720 15770 Info Unity BH.Services.Root.Services.AntiAliasingApplier:Apply(AntiAliasingGraphicsSettings) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/AntiAliasingApplier.cs:64)
2026.09.23 00:25:29.575 15720 15770 Info Unity BH.Services.Root.Services.SettingsApplier:Initialize() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/SettingsApplier.cs:60)
2026.09.23 00:25:29.575 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.575 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.575 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:220)
2026.09.23 00:25:29.575 15720 15770 Info Unity BH.Services.Root.<BuildWhenPanelReady>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootScope.cs:144)
2026.09.23 00:25:29.575 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.575 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:25:29.575 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:29.575 15720 15770 Info Unity
2026.09.23 00:25:29.577 15720 15975 Debug AudioTrack [audioTrackData][mute] 5s(f:12 m:5009 s:0 k:1284 cm:1284 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:29.585 15720 15770 Debug Unity InitializeOrResetSwapChain 2400x1080 hdr=0 samples=1
2026.09.23 00:25:29.595 15720 15994 Info SwappyDisplayManager Terminating looper thread
2026.09.23 00:25:29.597 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:29.597 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:29.597 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:29.597 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:29.597 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:29.597 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:29.597 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:29.598 15720 15770 Error qdgralloc GetGpuPixelFormat: No map for format: 0x38
2026.09.23 00:25:29.598 15720 15770 Error AdrenoUtils <validate_memory_layout_input_parmas:1962>: Unknown Format 0
2026.09.23 00:25:29.598 15720 15770 Error AdrenoUtils <adreno_init_memory_layout:4689>: Memory Layout input parameter validation failed!
2026.09.23 00:25:29.598 15720 15770 Error qdgralloc GetGpuResourceSizeAndDimensions Graphics metadata init failed
2026.09.23 00:25:29.598 15720 15770 Error Gralloc4 isSupported(1, 1, 56, 1, ...) failed with 1
2026.09.23 00:25:29.598 15720 15770 Error GraphicBufferAllocator Failed to allocate (4 x 4) layerCount 1 format 56 usage b00: 1
2026.09.23 00:25:29.598 15720 15770 Error AHardwareBuffer GraphicBuffer(w=4, h=4, lc=1) failed (Unknown error -1), handle=0x0
2026.09.23 00:25:29.623 15720 15770 Error SwappyDisplayManager dalvik.system.InMemoryDexClassLoader[DexPathList[[dex file "InMemoryDexFile[cookie=[0, -5476376616351089408]]"],nativeLibraryDirectories=[/system/lib64, /system_ext/lib64]]] couldn't find "libgame.so"
2026.09.23 00:25:29.623 15720 16018 Info SwappyDisplayManager Starting looper thread
2026.09.23 00:25:29.631 15720 15770 Info Unity [RootEntryPoint]: gv 0.14.1, sv 0.14.1, mg 1, Android, Independent, Debug
2026.09.23 00:25:29.631 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.631 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.631 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:59)
2026.09.23 00:25:29.631 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:29.631 15720 15770 Info Unity BH.Services.Root.RootEntryPoint:StartAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.631 15720 15770 Info Unity VContainer.Unity.AsyncStartableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:312)
2026.09.23 00:25:29.631 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.631 15720 15770 Info Unity
2026.09.23 00:25:29.635 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:29.704 15720 15770 Info Unity [FileLoaderService]: Load UserSettings at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/settings.json
2026.09.23 00:25:29.704 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.704 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.704 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.704 15720 15770 Info Unity BH.Core.Services.<Load>d__9`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:93)
2026.09.23 00:25:29.704 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.704 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.704 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.704 15720 15770 Info Unity Cysharp.Threading.Tasks.UnityWebRequestAsyncOperationConfiguredSource:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UnityAsyncExtensions.cs:1169)
2026.09.23 00:25:29.704 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:29.704 15720 15770 Info Unity
2026.09.23 00:25:29.707 15720 15770 Info Unity [SettingsApplier]: Set target FPS: 60
2026.09.23 00:25:29.707 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.707 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.707 15720 15770 Info Unity BH.Services.Root.Services.SettingsApplier:UpdateGraphics(GraphicsSettings) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/SettingsApplier.cs:200)
2026.09.23 00:25:29.707 15720 15770 Info Unity BH.Services.Root.Services.SettingsApplier:OnSettingsChanged(UserSettings) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/SettingsApplier.cs:106)
2026.09.23 00:25:29.707 15720 15770 Info Unity BH.Services.Root.<LoadSettings>d__13:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:141)
2026.09.23 00:25:29.707 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.707 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.707 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.707 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.707 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.707 15720 15770 Info Unity Cysharp.Threading.Tasks.UnityWebRequestAsyncOperationConfiguredSource:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UnityAsyncExtensions.cs:1169)
2026.09.23 00:25:29.707 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:29.707 15720 15770 Info Unity 
2026.09.23 00:25:29.713 15720 15770 Info Unity [OrientationService]: Orientation class: landscape (screen 2400x1080, aspect 2,222, roots 1)
2026.09.23 00:25:29.713 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.713 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.713 15720 15770 Info Unity BH.Services.Root.Services.OrientationService:TickPortrait(Int32, Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/OrientationService.cs:172)
2026.09.23 00:25:29.713 15720 15770 Info Unity BH.Services.Root.Services.OrientationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/OrientationService.cs:132)
2026.09.23 00:25:29.713 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:29.713 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.713 15720 15770 Info Unity 
2026.09.23 00:25:29.713 15720 15770 Info Unity [OrientationService]: Orientation lock: Unlock (context Shell, setting Unlock, level NotSpecified)
2026.09.23 00:25:29.713 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.713 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.713 15720 15770 Info Unity BH.Services.Root.Services.OrientationService:TickLock(Int32, Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/OrientationService.cs:227)
2026.09.23 00:25:29.713 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:29.713 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.713 15720 15770 Info Unity 
2026.09.23 00:25:29.714 15720 15770 Info Unity [UINavigationService]: layer '<none>', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:29.714 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.714 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.714 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.714 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:29.714 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:29.714 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:29.714 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.714 15720 15770 Info Unity 
2026.09.23 00:25:29.796 15720 15770 Info Unity [FileLoaderService]: Load GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:25:29.796 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.796 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.796 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.796 15720 15770 Info Unity BH.Core.Services.<Load>d__9`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:93)
2026.09.23 00:25:29.796 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.796 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.796 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.796 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.796 15720 15770 Info Unity
2026.09.23 00:25:29.824 15720 15770 Info Unity [ScopeManager]: Load scope MenuScope
2026.09.23 00:25:29.824 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.824 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.824 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:231)
2026.09.23 00:25:29.824 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:97)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.824 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsService.cs:106)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.824 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__15:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsStore.cs:78)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.824 15720 15770 Info Unity
2026.09.23 00:25:29.914 15720 15770 Info Unity [PlayerService]: LevelInitialized
2026.09.23 00:25:29.914 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.914 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveInitialize() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:503)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:194)
2026.09.23 00:25:29.914 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:InitLevel(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Menu.Services.<ActivateAsync>d__28:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:184)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:ActivateAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Activate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:126)
2026.09.23 00:25:29.914 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:209)
2026.09.23 00:25:29.914 15720 15770 Info Unity VContainer.Unity.LifetimeScope:CreateChildFromPrefab(TScope, IInstaller) (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:278)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:232)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:97)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsService.cs:106)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.914 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__15:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsStore.cs:78)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.914 15720 15770 Info Unity 
2026.09.23 00:25:29.916 15720 15770 Info Unity [PlayerService]: LevelStarted
2026.09.23 00:25:29.916 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.916 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStart() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:521)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:195)
2026.09.23 00:25:29.916 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:InitLevel(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Menu.Services.<ActivateAsync>d__28:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:184)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:ActivateAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Activate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:126)
2026.09.23 00:25:29.916 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:209)
2026.09.23 00:25:29.916 15720 15770 Info Unity VContainer.Unity.LifetimeScope:CreateChildFromPrefab(TScope, IInstaller) (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:278)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:232)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:97)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsService.cs:106)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.916 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__15:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsStore.cs:78)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.916 15720 15770 Info Unity
2026.09.23 00:25:29.927 15720 15770 Info Unity [InframeAvatarService]: Create avatar 0
2026.09.23 00:25:29.927 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.927 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:CreateAvatar() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:49)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Menu.Services.MenuAvatarService:CreateAvatarWithRun() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/MenuAvatarService.cs:80)
2026.09.23 00:25:29.927 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:195)
2026.09.23 00:25:29.927 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:InitLevel(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Menu.Services.<ActivateAsync>d__28:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:184)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:ActivateAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Activate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:126)
2026.09.23 00:25:29.927 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:209)
2026.09.23 00:25:29.927 15720 15770 Info Unity VContainer.Unity.LifetimeScope:CreateChildFromPrefab(TScope, IInstaller) (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:278)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:232)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:97)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsService.cs:106)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.927 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__15:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsStore.cs:78)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.927 15720 15770 Info Unity
2026.09.23 00:25:29.928 15720 15770 Info Unity [GameCycleService]: GameAlive
2026.09.23 00:25:29.928 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.928 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Shared.GameCycleService:ObserveAlive() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/GameCycleService.cs:116)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Shared.GameCycleService:Start() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/GameCycleService.cs:60)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Menu.Services.<ActivateAsync>d__28:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:199)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:ActivateAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Activate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:126)
2026.09.23 00:25:29.928 15720 15770 Info Unity VContainer.Unity.EntryPointDispatcher:Dispatch() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/EntryPointDispatcher.cs:32)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Build() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:209)
2026.09.23 00:25:29.928 15720 15770 Info Unity VContainer.Unity.LifetimeScope:CreateChildFromPrefab(TScope, IInstaller) (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:278)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:232)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Root.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/RootEntryPoint.cs:97)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__20:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsService.cs:106)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:29.928 15720 15770 Info Unity BH.Services.Root.Services.<LoadAsync>d__15:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/StatisticsStore.cs:78)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.928 15720 15770 Info Unity 
2026.09.23 00:25:29.930 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:29.932 15720 15770 Info Unity [ViewManager]: Show StartMenuView
2026.09.23 00:25:29.932 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.932 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.932 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:29.932 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:25:29.932 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:29.932 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:29.932 15720 15770 Info Unity BH.Services.Menu.MenuEntryPoint:Start() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/MenuEntryPoint.cs:31)
2026.09.23 00:25:29.932 15720 15770 Info Unity VContainer.Unity.StartableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:31)
2026.09.23 00:25:29.932 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.932 15720 15770 Info Unity 
2026.09.23 00:25:29.933 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:25:29.933 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.933 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.933 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.933 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:29.933 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:29.933 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:29.933 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:29.933 15720 15770 Info Unity 
2026.09.23 00:25:29.941 15720 15770 Info Unity [UINavigationService]: layer 'start-menu-screen', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:29.941 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:29.941 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:29.941 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:29.941 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:29.941 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:29.941 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:29.941 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:29.941 15720 15770 Info Unity 
2026.09.23 00:25:30.578 15720 15975 Debug AudioTrack [audioTrackData][mute] 6s(f:12 m:6010 s:0 k:2285 cm:2285 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:31.578 15720 15975 Debug AudioTrack [audioTrackData][mute] 7s(f:12 m:7009 s:0 k:3284 cm:3284 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:32.578 15720 15975 Debug AudioTrack [audioTrackData][mute] 8s(f:12 m:8009 s:0 k:4284 cm:4284 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:33.577 15720 15975 Debug AudioTrack [audioTrackData][mute] 9s(f:12 m:9008 s:0 k:5283 cm:5283 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:34.577 15720 15975 Debug AudioTrack [audioTrackData][mute] 10s(f:12 m:10009 s:0 k:6284 cm:6284 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:34.797 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_DOWN, id[0]=0, pointerCount=1, eventTime=1080958587, downTime=1080958587, phoneEventTime=00:25:34.780 } moveCount:0
2026.09.23 00:25:34.830 15720 15720 Warn MirrorManager this model don't Support
2026.09.23 00:25:34.910 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_UP, id[0]=0, pointerCount=1, eventTime=1080958711, downTime=1080958587, phoneEventTime=00:25:34.904 } moveCount:0
2026.09.23 00:25:34.949 15720 15770 Info Unity [ViewManager]: Hide StartMenuView
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:34.949 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:25:34.949 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:324)
2026.09.23 00:25:34.949 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:34.949 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.DynamicCallbackList:Invoke(EventBase, BaseVisualElementPanel, VisualElement, EventCallbackRegistry) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:379)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.EventCallbackRegistry:InvokeCallbacksBubbleUp(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:761)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEvent_BubbleUpCallbacks(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:405)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEventAcrossPropagationPath(EventBase, BaseVisualElementPanel, VisualElement, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:212)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:420)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.ClickDetector:SendClickEvent(EventBase) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/ClickDetector.cs:96)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.PointerUpEvent:PostDispatch(IPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/PointerEvents.cs:1639)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:431)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:SendPositionBasedEvent(Vector3, Vector3, Int32, Nullable`1, Func`3, TArg, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:257)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessPointerEvent(PointerEvent) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:211)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessInputForUIEvents() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:52)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:Update(UpdateMode) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:74)
2026.09.23 00:25:34.949 15720 15770 Info Unity UnityEngine.UIElements.UIElementsRuntimeUtility:UpdatePanels() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/UIElementsRuntimeUtility.cs:328)
2026.09.23 00:25:34.949 15720 15770 Info Unity 
2026.09.23 00:25:34.951 15720 15770 Info Unity [ViewManager]: Show LevelsView
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:34.951 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:34.951 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:25:34.951 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:34.951 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.DynamicCallbackList:Invoke(EventBase, BaseVisualElementPanel, VisualElement, EventCallbackRegistry) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:379)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.EventCallbackRegistry:InvokeCallbacksBubbleUp(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:761)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEvent_BubbleUpCallbacks(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:405)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEventAcrossPropagationPath(EventBase, BaseVisualElementPanel, VisualElement, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:212)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:420)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.ClickDetector:SendClickEvent(EventBase) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/ClickDetector.cs:96)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.PointerUpEvent:PostDispatch(IPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/PointerEvents.cs:1639)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:431)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:SendPositionBasedEvent(Vector3, Vector3, Int32, Nullable`1, Func`3, TArg, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:257)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessPointerEvent(PointerEvent) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:211)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessInputForUIEvents() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:52)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:Update(UpdateMode) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:74)
2026.09.23 00:25:34.951 15720 15770 Info Unity UnityEngine.UIElements.UIElementsRuntimeUtility:UpdatePanels() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/UIElementsRuntimeUtility.cs:328)
2026.09.23 00:25:34.951 15720 15770 Info Unity 
2026.09.23 00:25:34.954 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:35.005 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:35.018 15720 15770 Info Unity [UINavigationService]: layer 'levels-screen', focus target '<none>', 4 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:35.018 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:35.018 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:35.018 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:35.018 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:35.018 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:35.018 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:35.018 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:35.018 15720 15770 Info Unity 
2026.09.23 00:25:35.077 15720 15770 Info Unity [FileLoaderService]: Load LevelMeta at file:///data/data/com.vertoker.BulletHero/pram-shadow-files/assets/levels/new-zero-demo/metadata.json
2026.09.23 00:25:35.077 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:35.077 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:35.077 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:35.077 15720 15770 Info Unity BH.Core.Services.<LoadEnvelopeUri>d__19`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:372)
2026.09.23 00:25:35.077 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.077 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.077 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.077 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.077 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:35.077 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:35.077 15720 15770 Info Unity
2026.09.23 00:25:35.082 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:35.102 15720 15728 Info oker.BulletHero Background concurrent copying GC freed 10MB AllocSpace bytes, 3(80KB) LOS objects, 75% free, 3251KB/12MB, paused 260us,98us total 306.676ms
2026.09.23 00:25:35.121 15720 15770 Info Unity [FileLoaderService]: Load LevelStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/18df5f61-3aa4-4812-bf69-d357f2201bc3.json
2026.09.23 00:25:35.121 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:35.121 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:35.121 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:35.121 15720 15770 Info Unity BH.Core.Services.<Load>d__9`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:93)
2026.09.23 00:25:35.121 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.121 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.121 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.121 15720 15770 Info Unity Cysharp.Threading.Tasks.UnityWebRequestAsyncOperationConfiguredSource:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UnityAsyncExtensions.cs:1169)
2026.09.23 00:25:35.121 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:35.121 15720 15770 Info Unity
2026.09.23 00:25:35.134 15720 15770 Info Unity [LogResult]: Texture file:///data/data/com.vertoker.BulletHero/pram-shadow-files/assets/levels/new-zero-demo/logo.jpg: 512x512 -> 512x512 ETC2_RGB, mips=10, wrap=Clamp
2026.09.23 00:25:35.134 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:35.134 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:35.134 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:35.134 15720 15770 Info Unity BH.Core.Utils.TextureDecoder:LogResult(Texture2D, ImageHeader&, TextureLoadPlan&, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Utils/TextureDecoder.cs:236)
2026.09.23 00:25:35.134 15720 15770 Info Unity BH.Core.Utils.TextureDecoder:Decode(Byte[], TextureLoadPlan&, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Utils/TextureDecoder.cs:95)
2026.09.23 00:25:35.134 15720 15770 Info Unity BH.Core.Services.Loaders.<Load>d__5:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/Loaders/FileResourceLoader.cs:63)
2026.09.23 00:25:35.134 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.134 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.134 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.134 15720 15770 Info Unity Cysharp.Threading.Tasks.UnityWebRequestAsyncOperationConfiguredSource:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UnityAsyncExtensions.cs:1169)
2026.09.23 00:25:35.134 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:203)
2026.09.23 00:25:35.134 15720 15770 Info Unity 
2026.09.23 00:25:35.135 15720 15770 Info Unity [ResourceManager]: Load resourceId: ResourceId=1, type: Texture, uriType: LevelPath, uri: logo.jpg
2026.09.23 00:25:35.135 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:35.135 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:35.135 15720 15770 Info Unity BH.Core.Services.<Load>d__5:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/ResourceManager.cs:89)
2026.09.23 00:25:35.135 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.135 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.135 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.135 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:35.135 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:35.135 15720 15770 Info Unity Cysharp.Threading.Tasks.UnityWebRequestAsyncOperationConfiguredSource:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UnityAsyncExtensions.cs:1169)
2026.09.23 00:25:35.135 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:203)
2026.09.23 00:25:35.135 15720 15770 Info Unity
2026.09.23 00:25:35.160 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:35.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 11s(f:52 m:11009 s:0 k:621 cm:621 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:36.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 12s(f:52 m:12008 s:0 k:1620 cm:1620 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:37.231 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_DOWN, id[0]=0, pointerCount=1, eventTime=1080961026, downTime=1080961026, phoneEventTime=00:25:37.220 } moveCount:0
2026.09.23 00:25:37.292 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_UP, id[0]=0, pointerCount=1, eventTime=1080961092, downTime=1080961026, phoneEventTime=00:25:37.286 } moveCount:0
2026.09.23 00:25:37.317 15720 15770 Info Unity [ViewManager]: Hide LevelsView
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:37.317 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:25:37.317 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:324)
2026.09.23 00:25:37.317 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:37.317 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Services.Menu.Views.<LoadLevel>d__32:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Views/LevelsView.cs:269)
2026.09.23 00:25:37.317 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Services.Menu.Views.LevelsView:LoadLevel(LevelMetaInfo, CancellationToken) (at <no-source>:1)
2026.09.23 00:25:37.317 15720 15770 Info Unity System.Func`3:Invoke(T1, T2) (at <no-source>:1)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Shared.Async.<CallAsync>d__6:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Async/AsyncRunner`1.cs:38)
2026.09.23 00:25:37.317 15720 15770 Info Unity System.Runtime.CompilerServices.AsyncVoidMethodBuilder:Start(TStateMachine&) (at <no-source>:1)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Shared.Async.AsyncRunner`1:CallAsync(T1) (at <no-source>:1)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Services.Menu.Views.LevelsView:<InitializeImpl>b__21_0(LevelMetaInfo) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Views/LevelsView.cs:130)
2026.09.23 00:25:37.317 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:37.317 15720 15770 Info Unity UniRx.Subscribe`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/Observer.cs:165)
2026.09.23 00:25:37.317 15720 15770 Info Unity UniRx.Subject`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/Subjects/Subject.cs:62)
2026.09.23 00:25:37.317 15720 15770 Info Unity BH.Services.Shared.Levels.LevelBrowserView:Choose(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/Levels/LevelBrowserView.cs:533)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.DynamicCallbackList:Invoke(EventBase, BaseVisualElementPanel, VisualElement, EventCallbackRegistry) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:379)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.EventCallbackRegistry:InvokeCallbacksBubbleUp(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:761)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEvent_BubbleUpCallbacks(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:405)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEventAcrossPropagationPath(EventBase, BaseVisualElementPanel, VisualElement, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:212)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:420)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.ClickDetector:SendClickEvent(EventBase) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/ClickDetector.cs:96)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.PointerUpEvent:PostDispatch(IPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/PointerEvents.cs:1639)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:431)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:SendPositionBasedEvent(Vector3, Vector3, Int32, Nullable`1, Func`3, TArg, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:257)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessPointerEvent(PointerEvent) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:211)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessInputForUIEvents() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:52)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:Update(UpdateMode) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:74)
2026.09.23 00:25:37.317 15720 15770 Info Unity UnityEngine.UIElements.UIElementsRuntimeUtility:UpdatePanels() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/UIElementsRuntimeUtility.cs:328)
2026.09.23 00:25:37.317 15720 15770 Info Unity
2026.09.23 00:25:37.322 15720 15770 Info Unity [ViewManager]: Show LevelView
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:37.322 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:37.322 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:25:37.322 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:37.322 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Services.Menu.Views.<LoadLevel>d__32:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Views/LevelsView.cs:269)
2026.09.23 00:25:37.322 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Services.Menu.Views.LevelsView:LoadLevel(LevelMetaInfo, CancellationToken) (at <no-source>:1)
2026.09.23 00:25:37.322 15720 15770 Info Unity System.Func`3:Invoke(T1, T2) (at <no-source>:1)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Shared.Async.<CallAsync>d__6:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Async/AsyncRunner`1.cs:38)
2026.09.23 00:25:37.322 15720 15770 Info Unity System.Runtime.CompilerServices.AsyncVoidMethodBuilder:Start(TStateMachine&) (at <no-source>:1)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Shared.Async.AsyncRunner`1:CallAsync(T1) (at <no-source>:1)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Services.Menu.Views.LevelsView:<InitializeImpl>b__21_0(LevelMetaInfo) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Views/LevelsView.cs:130)
2026.09.23 00:25:37.322 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:37.322 15720 15770 Info Unity UniRx.Subscribe`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/Observer.cs:165)
2026.09.23 00:25:37.322 15720 15770 Info Unity UniRx.Subject`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/Subjects/Subject.cs:62)
2026.09.23 00:25:37.322 15720 15770 Info Unity BH.Services.Shared.Levels.LevelBrowserView:Choose(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/Levels/LevelBrowserView.cs:533)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.DynamicCallbackList:Invoke(EventBase, BaseVisualElementPanel, VisualElement, EventCallbackRegistry) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:379)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.EventCallbackRegistry:InvokeCallbacksBubbleUp(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventCallbackRegistry.cs:761)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEvent_BubbleUpCallbacks(EventBase, BaseVisualElementPanel, VisualElement) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:405)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.EventDispatchUtilities:HandleEventAcrossPropagationPath(EventBase, BaseVisualElementPanel, VisualElement, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/EventDispatchUtilities.cs:212)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:420)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.ClickDetector:SendClickEvent(EventBase) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/ClickDetector.cs:96)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.PointerUpEvent:PostDispatch(IPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/Events/PointerEvents.cs:1639)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.EventDispatcher:ProcessEvent(EventBase, BaseVisualElementPanel) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/EventDispatcher.cs:431)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:SendPositionBasedEvent(Vector3, Vector3, Int32, Nullable`1, Func`3, TArg, Boolean) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:257)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessPointerEvent(PointerEvent) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:211)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.InputForUIProcessor:ProcessInputForUIEvents() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.InputForUIProcessor.cs:52)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.DefaultEventSystem:Update(UpdateMode) (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/GameObjects/DefaultEventSystem.cs:74)
2026.09.23 00:25:37.322 15720 15770 Info Unity UnityEngine.UIElements.UIElementsRuntimeUtility:UpdatePanels() (at /home/bokken/build/output/unity/unity/Modules/UIElements/Core/UIElementsRuntimeUtility.cs:328)
2026.09.23 00:25:37.322 15720 15770 Info Unity
2026.09.23 00:25:37.381 15720 15770 Info Unity [UINavigationService]: layer 'level-view', focus target '<none>', 2 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:37.381 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:37.381 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:37.381 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:37.381 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:37.381 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:37.381 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:37.381 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:37.381 15720 15770 Info Unity
2026.09.23 00:25:37.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 13s(f:52 m:13008 s:0 k:2620 cm:2620 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:38.618 15720 15975 Debug AudioTrack [audioTrackData][mute] 14s(f:52 m:14009 s:0 k:3621 cm:3621 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:39.593 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_DOWN, id[0]=0, pointerCount=1, eventTime=1080963395, downTime=1080963395, phoneEventTime=00:25:39.589 } moveCount:0
2026.09.23 00:25:39.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 15s(f:52 m:15008 s:0 k:4620 cm:4620 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:39.700 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_UP, id[0]=0, pointerCount=1, eventTime=1080963503, downTime=1080963395, phoneEventTime=00:25:39.697 } moveCount:0
2026.09.23 00:25:40.424 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_DOWN, id[0]=0, pointerCount=1, eventTime=1080964223, downTime=1080964223, phoneEventTime=00:25:40.417 } moveCount:0
2026.09.23 00:25:40.507 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_UP, id[0]=0, pointerCount=1, eventTime=1080964311, downTime=1080964223, phoneEventTime=00:25:40.505 } moveCount:0
2026.09.23 00:25:40.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 16s(f:52 m:16008 s:0 k:5620 cm:5620 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:41.617 15720 15975 Debug AudioTrack [audioTrackData][mute] 17s(f:52 m:17008 s:0 k:6620 cm:6620 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:42.627 15720 15975 Debug AudioTrack [audioTrackData][mute] 18s(f:52 m:18018 s:0 k:7630 cm:7630 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:42.730 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_DOWN, id[0]=0, pointerCount=1, eventTime=1080966530, downTime=1080966530, phoneEventTime=00:25:42.724 } moveCount:0
2026.09.23 00:25:42.852 15720 15720 Debug MIUIInput [MotionEvent] ViewRootImpl windowName 'com.vertoker.BulletHero/com.unity3d.player.UnityPlayerGameActivity', { action=ACTION_UP, id[0]=0, pointerCount=1, eventTime=1080966655, downTime=1080966530, phoneEventTime=00:25:42.848 } moveCount:0
2026.09.23 00:25:42.901 15720 15770 Info Unity [ScopeManager]: Unload scope MenuScope
2026.09.23 00:25:42.901 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.901 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.901 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:239)
2026.09.23 00:25:42.901 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.901 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.901 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.901 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.901 15720 15770 Info Unity 
2026.09.23 00:25:42.904 15720 15770 Info Unity [PlayerService]: LevelStopped
2026.09.23 00:25:42.904 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.904 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStop() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:530)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:DisposeLevel() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:253)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Deactivate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:146)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Menu.Services.MenuBackgroundService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/MenuBackgroundService.cs:61)
2026.09.23 00:25:42.904 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.904 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.904 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.904 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.904 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.904 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.904 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.904 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.904 15720 15770 Info Unity
2026.09.23 00:25:42.909 15720 15770 Info Unity [InframeAvatarService]: Destroy avatar 0
2026.09.23 00:25:42.909 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.909 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:DestroyAvatar(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:58)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Menu.Services.MenuAvatarService:DestroyAvatar() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/MenuAvatarService.cs:100)
2026.09.23 00:25:42.909 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:DisposeLevel() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:253)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Deactivate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:146)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Menu.Services.MenuBackgroundService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/MenuBackgroundService.cs:61)
2026.09.23 00:25:42.909 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.909 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.909 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.909 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.909 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.909 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.909 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.909 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.909 15720 15770 Info Unity
2026.09.23 00:25:42.910 15720 15770 Info Unity [PlayerService]: LevelDisposed
2026.09.23 00:25:42.910 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.910 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveDispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:512)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:DisposeLevel() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:254)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Menu.Services.BackgroundBotService:Deactivate() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/BackgroundBotService.cs:146)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Menu.Services.MenuBackgroundService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Menu/Services/MenuBackgroundService.cs:61)
2026.09.23 00:25:42.910 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.910 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.910 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.910 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.910 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.910 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.910 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.910 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.910 15720 15770 Info Unity 
2026.09.23 00:25:42.914 15720 15770 Info Unity [ViewManager]: Hide LevelView
2026.09.23 00:25:42.914 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.914 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.914 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:25:42.914 15720 15770 Info Unity SimpleUITK.ViewManager:InternalHide(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:354)
2026.09.23 00:25:42.914 15720 15770 Info Unity SimpleUITK.ViewManager:UnregisterView(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:94)
2026.09.23 00:25:42.914 15720 15770 Info Unity SimpleUITK.ViewManager:ClearOwner(Object) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:128)
2026.09.23 00:25:42.914 15720 15770 Info Unity SimpleUITK.ViewLayer:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewLayer.cs:106)
2026.09.23 00:25:42.914 15720 15770 Info Unity BH.Services.Root.Services.RootChildService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootChildService.cs:78)
2026.09.23 00:25:42.914 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.914 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.914 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.914 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.914 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.914 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.914 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.914 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.914 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.914 15720 15770 Info Unity
2026.09.23 00:25:42.916 15720 15770 Info Unity [ViewManager]: Show LevelsView
2026.09.23 00:25:42.916 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.916 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.916 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:42.916 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShowUntilWindow() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:381)
2026.09.23 00:25:42.916 15720 15770 Info Unity SimpleUITK.ViewManager:UnregisterView(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:94)
2026.09.23 00:25:42.916 15720 15770 Info Unity SimpleUITK.ViewManager:ClearOwner(Object) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:128)
2026.09.23 00:25:42.916 15720 15770 Info Unity SimpleUITK.ViewLayer:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewLayer.cs:106)
2026.09.23 00:25:42.916 15720 15770 Info Unity BH.Services.Root.Services.RootChildService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootChildService.cs:78)
2026.09.23 00:25:42.916 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.916 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.916 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.916 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.916 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.916 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.916 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.916 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.916 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.916 15720 15770 Info Unity 
2026.09.23 00:25:42.917 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:42.920 15720 15770 Info Unity [ViewManager]: Hide LevelsView
2026.09.23 00:25:42.920 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.920 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.920 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:25:42.920 15720 15770 Info Unity SimpleUITK.ViewManager:InternalHide(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:354)
2026.09.23 00:25:42.920 15720 15770 Info Unity SimpleUITK.ViewManager:UnregisterView(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:94)
2026.09.23 00:25:42.920 15720 15770 Info Unity SimpleUITK.ViewManager:ClearOwner(Object) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:128)
2026.09.23 00:25:42.920 15720 15770 Info Unity SimpleUITK.ViewLayer:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewLayer.cs:106)
2026.09.23 00:25:42.920 15720 15770 Info Unity BH.Services.Root.Services.RootChildService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootChildService.cs:78)
2026.09.23 00:25:42.920 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.920 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.920 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.920 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.920 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.920 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.920 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.920 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.920 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.920 15720 15770 Info Unity
2026.09.23 00:25:42.922 15720 15770 Info Unity [ViewManager]: Show StartMenuView
2026.09.23 00:25:42.922 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.922 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.922 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:42.922 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShowUntilWindow() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:381)
2026.09.23 00:25:42.922 15720 15770 Info Unity SimpleUITK.ViewManager:UnregisterView(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:94)
2026.09.23 00:25:42.922 15720 15770 Info Unity SimpleUITK.ViewManager:ClearOwner(Object) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:128)
2026.09.23 00:25:42.922 15720 15770 Info Unity SimpleUITK.ViewLayer:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewLayer.cs:106)
2026.09.23 00:25:42.922 15720 15770 Info Unity BH.Services.Root.Services.RootChildService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootChildService.cs:78)
2026.09.23 00:25:42.922 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.922 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.922 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.922 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.922 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.922 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.922 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.922 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.922 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.922 15720 15770 Info Unity 
2026.09.23 00:25:42.924 15720 15770 Info Unity [ViewManager]: Hide StartMenuView
2026.09.23 00:25:42.924 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.924 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.924 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:25:42.924 15720 15770 Info Unity SimpleUITK.ViewManager:InternalHide(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:354)
2026.09.23 00:25:42.924 15720 15770 Info Unity SimpleUITK.ViewManager:UnregisterView(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:94)
2026.09.23 00:25:42.924 15720 15770 Info Unity SimpleUITK.ViewManager:ClearOwner(Object) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:128)
2026.09.23 00:25:42.924 15720 15770 Info Unity SimpleUITK.ViewLayer:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewLayer.cs:106)
2026.09.23 00:25:42.924 15720 15770 Info Unity BH.Services.Root.Services.RootChildService:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/RootChildService.cs:78)
2026.09.23 00:25:42.924 15720 15770 Info Unity VContainer.Internal.CompositeDisposable:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Internal/CompositeDisposable.cs:22)
2026.09.23 00:25:42.924 15720 15770 Info Unity VContainer.ScopedContainer:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Container.cs:147)
2026.09.23 00:25:42.924 15720 15770 Info Unity VContainer.Unity.LifetimeScope:DisposeCore() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:180)
2026.09.23 00:25:42.924 15720 15770 Info Unity VContainer.Unity.LifetimeScope:Dispose() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/LifetimeScope.cs:171)
2026.09.23 00:25:42.924 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Unload() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:240)
2026.09.23 00:25:42.924 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:211)
2026.09.23 00:25:42.924 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.924 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.924 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.924 15720 15770 Info Unity
2026.09.23 00:25:42.929 15720 15770 Info Unity [ScopeManager]: Load scope GameScope
2026.09.23 00:25:42.929 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.929 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.929 15720 15770 Info Unity BH.Services.Root.Services.ScopeManager:Open(String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:231)
2026.09.23 00:25:42.929 15720 15770 Info Unity BH.Services.Root.Services.<Swap>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/ScopeManager.cs:212)
2026.09.23 00:25:42.929 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.929 15720 15770 Info Unity Cysharp.Threading.Tasks.DelayFramePromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:658)
2026.09.23 00:25:42.929 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:25:42.929 15720 15770 Info Unity 
2026.09.23 00:25:42.945 15720 15770 Info Unity [UINavigationService]: layer '<none>', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:42.945 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.945 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.945 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:42.945 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:42.945 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:42.945 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:42.945 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:42.945 15720 15770 Info Unity 
2026.09.23 00:25:42.968 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:42.972 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:42.978 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:25:42.978 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.978 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.978 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:42.978 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:42.978 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.978 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:42.978 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:42.978 15720 15770 Info Unity 
2026.09.23 00:25:42.993 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:42.999 15720 15770 Info Unity [FileLoaderService]: Save LevelStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/18df5f61-3aa4-4812-bf69-d357f2201bc3.json
2026.09.23 00:25:42.999 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:42.999 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:42.999 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:42.999 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:42.999 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:42.999 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:42.999 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:42.999 15720 15770 Info Unity 
2026.09.23 00:25:43.310 15720 15770 Info Unity [FileLoaderService]: Load Level at file:///data/data/com.vertoker.BulletHero/pram-shadow-files/assets/levels/new-zero-demo/level.blob
2026.09.23 00:25:43.310 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:43.310 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:43.310 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:43.310 15720 15770 Info Unity BH.Core.Services.<LoadEnvelopeUri>d__19`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:372)
2026.09.23 00:25:43.310 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:43.310 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:43.310 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:43.310 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:43.310 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:43.310 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:43.310 15720 15770 Info Unity
2026.09.23 00:25:43.644 15720 15975 Debug AudioTrack [audioTrackData][mute] 19s(f:72 m:19015 s:0 k:747 cm:747 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:44.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 20s(f:72 m:20008 s:0 k:1740 cm:1740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:45.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 21s(f:72 m:21009 s:0 k:2741 cm:2741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:46.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 22s(f:72 m:22008 s:0 k:3740 cm:3740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:47.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 23s(f:72 m:23008 s:0 k:4740 cm:4740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:47.902 15720 16022 Warn Unity Stopping profiler. Profiler is not able to send data to the Unity Editor or a file fast enough!
2026.09.23 00:25:47.902 15720 16022 Warn Unity Please reduce frame rate using VSync Quality Settings or Application.targetFrameRate api. Use wired connection to a device.
2026.09.23 00:25:47.902 15720 16022 Warn Unity Buffered 134250496 bytes while maximum allowed value by Profiler.maxUsedMemory is 134217728 bytes.
2026.09.23 00:25:48.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 24s(f:72 m:24008 s:0 k:5740 cm:5740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:49.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 25s(f:72 m:25009 s:0 k:6741 cm:6741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:50.415 15720 15770 Info Unity [OrientationService]: Orientation lock: Horizontal (context Level, setting Unlock, level Horizontal)
2026.09.23 00:25:50.415 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:50.415 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:50.415 15720 15770 Info Unity BH.Services.Root.Services.OrientationService:TickLock(Int32, Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/OrientationService.cs:227)
2026.09.23 00:25:50.415 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:50.415 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:50.415 15720 15770 Info Unity
2026.09.23 00:25:50.416 15720 15770 Info Unity SetGameState: isLoading: true, mode: UNKNOWN, label: -4, quality: 0
2026.09.23 00:25:50.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 26s(f:72 m:26009 s:0 k:7741 cm:7741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:50.675 15720 15770 Info Unity [LogResult]: Texture file:///data/data/com.vertoker.BulletHero/pram-shadow-files/assets/levels/new-zero-demo/FeaturePixelBackground.png: 128x128 -> 128x128 ETC2_RGBA8, mips=8, wrap=Clamp
2026.09.23 00:25:50.675 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:50.675 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:50.675 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:50.675 15720 15770 Info Unity BH.Core.Utils.TextureDecoder:LogResult(Texture2D, ImageHeader&, TextureLoadPlan&, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Utils/TextureDecoder.cs:236)
2026.09.23 00:25:50.675 15720 15770 Info Unity BH.Core.Utils.TextureDecoder:Decode(Byte[], TextureLoadPlan&, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Utils/TextureDecoder.cs:95)
2026.09.23 00:25:50.675 15720 15770 Info Unity BH.Core.Services.Loaders.<Load>d__5:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/Loaders/FileResourceLoader.cs:63)
2026.09.23 00:25:50.675 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:50.675 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:50.675 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:50.675 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:50.675 15720 15770 Info Unity
2026.09.23 00:25:51.118 15720 15770 Info Unity [ResourceManager]: Load resourceId: ResourceId=2, type: Texture, uriType: LevelPath, uri: FeaturePixelBackground.png
2026.09.23 00:25:51.118 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:51.118 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:51.118 15720 15770 Info Unity BH.Core.Services.<Load>d__5:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/ResourceManager.cs:89)
2026.09.23 00:25:51.118 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.118 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:51.118 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.118 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:51.118 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.118 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.118 15720 15770 Info Unity
2026.09.23 00:25:51.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 27s(f:72 m:27008 s:0 k:8740 cm:8740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:51.872 15720 15770 Info Unity [ResourceManager]: Load resourceId: ResourceId=3, type: Audio, uriType: LevelPath, uri: Dunderpatrullen - 10 - 1up Muncher.ogg
2026.09.23 00:25:51.872 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:51.872 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:51.872 15720 15770 Info Unity BH.Core.Services.<Load>d__5:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/ResourceManager.cs:89)
2026.09.23 00:25:51.872 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.872 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder`1:SetResult(T) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:201)
2026.09.23 00:25:51.872 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.872 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:51.872 15720 15770 Info Unity
2026.09.23 00:25:51.915 15720 15770 Info Unity SetGameState: isLoading: false, mode: UNKNOWN, label: 0, quality: 0
2026.09.23 00:25:51.954 15720 15770 Info Unity Handle cmd APP_CMD_LOW_MEMORY(10)
2026.09.23 00:25:51.976 15720 15770 Warn Unity [LowMemoryService]: Low memory warning #1
2026.09.23 00:25:51.976 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:51.976 15720 15770 Warn Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:51.976 15720 15770 Warn Unity BH.Services.Root.Services.LowMemoryService:OnLowMemory() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:141)
2026.09.23 00:25:51.976 15720 15770 Warn Unity UnityEngine.LowMemoryCallback:Invoke() (at <no-source>:1)
2026.09.23 00:25:51.976 15720 15770 Warn Unity UnityEngine.Application:CallLowMemory(ApplicationMemoryUsage) (at /home/bokken/build/output/unity/unity/Runtime/Export/Application/Application.cs:125)
2026.09.23 00:25:51.976 15720 15770 Warn Unity
2026.09.23 00:25:52.310 15720 15770 Info Unity [LevelStateBuilder]: Shrunk LevelState: object capacity 54755 -> 512
2026.09.23 00:25:52.310 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:52.310 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:52.310 15720 15770 Info Unity BH.Core.LevelStateBuilder:ShrinkLevelState(LevelState&, Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/LevelStateBuilder.cs:222)
2026.09.23 00:25:52.310 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:Sweep() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:128)
2026.09.23 00:25:52.310 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:TryAnswer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:159)
2026.09.23 00:25:52.310 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:OnLowMemory() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:147)
2026.09.23 00:25:52.310 15720 15770 Info Unity UnityEngine.LowMemoryCallback:Invoke() (at <no-source>:1)
2026.09.23 00:25:52.310 15720 15770 Info Unity UnityEngine.Application:CallLowMemory(ApplicationMemoryUsage) (at /home/bokken/build/output/unity/unity/Runtime/Export/Application/Application.cs:125)
2026.09.23 00:25:52.310 15720 15770 Info Unity
2026.09.23 00:25:52.471 15720 15995 Debug Unity Unloading 5 Unused Serialized files (Serialized files now loaded: 4)
2026.09.23 00:25:52.471 15720 15770 Info Unity [LowMemoryService]: Low memory sweep #1: managed 195 MB -> 194 MB
2026.09.23 00:25:52.471 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:52.471 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:52.471 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:Sweep() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:135)
2026.09.23 00:25:52.471 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:TryAnswer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:159)
2026.09.23 00:25:52.471 15720 15770 Info Unity BH.Services.Root.Services.LowMemoryService:OnLowMemory() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/LowMemoryService.cs:147)
2026.09.23 00:25:52.471 15720 15770 Info Unity UnityEngine.LowMemoryCallback:Invoke() (at <no-source>:1)
2026.09.23 00:25:52.471 15720 15770 Info Unity UnityEngine.Application:CallLowMemory(ApplicationMemoryUsage) (at /home/bokken/build/output/unity/unity/Runtime/Export/Application/Application.cs:125)
2026.09.23 00:25:52.471 15720 15770 Info Unity
2026.09.23 00:25:52.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 28s(f:72 m:28008 s:0 k:9740 cm:9740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:52.955 15720 15770 Debug Unity Unloading 2 unused Assets / (Unknown). Loaded Objects now: 7641.
2026.09.23 00:25:52.955 15720 15770 Debug Unity Memory consumption went from 427.3 MB to 427.4 MB.
2026.09.23 00:25:52.978 15720 15770 Debug Unity Total: 461.481771 ms (FindLiveObjects: 0.724844 ms CreateObjectMapping: 1.335938 ms MarkObjects: 459.084427 ms  DeleteObjects: 0.193334 ms)
2026.09.23 00:25:52.978 15720 15770 Debug Unity
2026.09.23 00:25:53.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 29s(f:72 m:29010 s:0 k:10742 cm:10742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:54.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 30s(f:72 m:30009 s:0 k:11741 cm:11741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:55.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 31s(f:72 m:31008 s:0 k:12740 cm:12740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:56.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 32s(f:72 m:32009 s:0 k:13741 cm:13741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:57.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 33s(f:72 m:33008 s:0 k:14740 cm:14740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:58.438 15720 15770 Info Unity [PlayerService]: LevelInitialized
2026.09.23 00:25:58.438 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:58.438 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:58.438 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveInitialize() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:503)
2026.09.23 00:25:58.438 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:194)
2026.09.23 00:25:58.438 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:58.438 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:58.438 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:58.438 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:58.438 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:58.438 15720 15770 Info Unity 
2026.09.23 00:25:58.459 15720 15770 Info Unity [PlayerService]: LevelStarted
2026.09.23 00:25:58.459 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:58.459 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:58.459 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStart() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:521)
2026.09.23 00:25:58.459 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:25:58.459 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:195)
2026.09.23 00:25:58.459 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:58.459 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:58.459 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:58.459 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:58.459 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:58.459 15720 15770 Info Unity
2026.09.23 00:25:58.480 15720 15770 Info Unity [InframeAvatarService]: Create avatar 1
2026.09.23 00:25:58.480 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:58.480 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:58.480 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:CreateAvatar() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:49)
2026.09.23 00:25:58.480 15720 15770 Info Unity BH.Services.Game.Services.GameAvatarService:CreateAvatarWithRun() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/Services/GameAvatarService.cs:94)
2026.09.23 00:25:58.480 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:58.480 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:25:58.480 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:195)
2026.09.23 00:25:58.480 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:58.480 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:58.480 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:58.480 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:58.480 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:58.480 15720 15770 Info Unity
2026.09.23 00:25:58.553 15720 15770 Info Unity [GameCycleService]: GameAlive
2026.09.23 00:25:58.553 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:58.553 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:58.553 15720 15770 Info Unity BH.Services.Shared.GameCycleService:ObserveAlive() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/GameCycleService.cs:116)
2026.09.23 00:25:58.553 15720 15770 Info Unity BH.Services.Shared.GameCycleService:Start() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/GameCycleService.cs:60)
2026.09.23 00:25:58.553 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:58.553 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:25:58.553 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:195)
2026.09.23 00:25:58.553 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:58.553 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:58.553 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:58.553 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:58.553 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:58.553 15720 15770 Info Unity
2026.09.23 00:25:58.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 34s(f:72 m:34009 s:0 k:15741 cm:15741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:59.390 15720 15770 Info Unity [PlayerService]: LevelStopped
2026.09.23 00:25:59.390 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.390 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStop() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:530)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:134)
2026.09.23 00:25:59.390 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Game.GameEntryPoint:PrepareBotAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Game.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:93)
2026.09.23 00:25:59.390 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.390 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:198)
2026.09.23 00:25:59.390 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.390 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.390 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:59.390 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.390 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.390 15720 15770 Info Unity
2026.09.23 00:25:59.393 15720 15770 Info Unity [ViewManager]: Show GameResultView
2026.09.23 00:25:59.393 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.393 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.393 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:25:59.393 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:25:59.393 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:25:59.393 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:25:59.393 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:59.393 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:134)
2026.09.23 00:25:59.393 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:59.393 15720 15770 Info Unity BH.Services.Game.GameEntryPoint:PrepareBotAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:59.393 15720 15770 Info Unity BH.Services.Game.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:93)
2026.09.23 00:25:59.393 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.393 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.393 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:198)
2026.09.23 00:25:59.393 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.393 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.393 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:59.393 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.393 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.393 15720 15770 Info Unity 
2026.09.23 00:25:59.410 15720 15770 Info Unity [InframeAvatarService]: Destroy avatar 1
2026.09.23 00:25:59.410 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.410 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:DestroyAvatar(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:58)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Game.Services.GameAvatarService:DestroyAvatarNow() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/Services/GameAvatarService.cs:116)
2026.09.23 00:25:59.410 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:134)
2026.09.23 00:25:59.410 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:Start(TStateMachine&) (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:111)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Game.GameEntryPoint:PrepareBotAsync(CancellationToken) (at <no-source>:1)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Game.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:93)
2026.09.23 00:25:59.410 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.410 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Root.Services.<InitLevel>d__44:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:198)
2026.09.23 00:25:59.410 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.410 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:25:59.410 15720 15770 Info Unity BH.Services.Root.Services.<BuildLevelAsync>d__45:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:243)
2026.09.23 00:25:59.410 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.410 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.410 15720 15770 Info Unity
2026.09.23 00:25:59.458 15720 15770 Info Unity [UINavigationService]: layer 'game-result-screen', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:25:59.458 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.458 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.458 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:59.458 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:25:59.458 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:25:59.458 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:25:59.458 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:25:59.458 15720 15770 Info Unity
2026.09.23 00:25:59.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 35s(f:72 m:35009 s:0 k:16741 cm:16741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:25:59.735 15720 15770 Debug nativeloader Load /data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/lib/arm64/liblightside_gpu.so using class loader ns clns-4 (caller=/data/app/~~wHmikjRn1zY1f_kSalpLQA==/com.vertoker.BulletHero-OZDfjQw1ZDu9v5XvwbSnNA==/base.apk): ok
2026.09.23 00:25:59.790 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:25:59.790 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.790 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.790 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:59.790 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:59.790 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.790 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.790 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.790 15720 15770 Info Unity
2026.09.23 00:25:59.791 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:25:59.791 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.791 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.791 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:59.791 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:59.791 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.791 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.791 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.791 15720 15770 Info Unity
2026.09.23 00:25:59.833 15720 15770 Info Unity [FileLoaderService]: Save LevelStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/18df5f61-3aa4-4812-bf69-d357f2201bc3.json
2026.09.23 00:25:59.833 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:25:59.833 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:25:59.833 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:25:59.833 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:25:59.833 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:25:59.833 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:25:59.833 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:25:59.833 15720 15770 Info Unity
2026.09.23 00:26:00.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 36s(f:72 m:36008 s:0 k:17740 cm:17740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:01.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 37s(f:72 m:37008 s:0 k:18740 cm:18740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:02.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 38s(f:72 m:38008 s:0 k:19740 cm:19740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:03.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 39s(f:72 m:39008 s:0 k:20740 cm:20740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:04.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 40s(f:72 m:40008 s:0 k:21740 cm:21740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:05.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 41s(f:72 m:41008 s:0 k:22740 cm:22740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:06.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 42s(f:72 m:42008 s:0 k:23740 cm:23740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:07.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 43s(f:72 m:43008 s:0 k:24740 cm:24740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:08.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 44s(f:72 m:44008 s:0 k:25740 cm:25740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:09.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 45s(f:72 m:45010 s:0 k:26742 cm:26742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:10.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 46s(f:72 m:46008 s:0 k:27740 cm:27740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:11.647 15720 15975 Debug AudioTrack [audioTrackData][mute] 47s(f:72 m:47018 s:0 k:28750 cm:28750 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:12.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 48s(f:72 m:48008 s:0 k:29740 cm:29740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:13.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 49s(f:72 m:49008 s:0 k:30740 cm:30740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:14.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 50s(f:72 m:50008 s:0 k:31740 cm:31740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:15.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 51s(f:72 m:51008 s:0 k:32740 cm:32740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:16.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 52s(f:72 m:52008 s:0 k:33740 cm:33740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:17.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 53s(f:72 m:53008 s:0 k:34740 cm:34740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:18.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 54s(f:72 m:54008 s:0 k:35740 cm:35740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:19.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 55s(f:72 m:55008 s:0 k:36740 cm:36740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:20.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 56s(f:72 m:56008 s:0 k:37740 cm:37740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:21.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 57s(f:72 m:57009 s:0 k:38741 cm:38741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:22.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 58s(f:72 m:58008 s:0 k:39740 cm:39740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:23.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 59s(f:72 m:59009 s:0 k:40741 cm:40741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:24.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 60s(f:72 m:60007 s:0 k:41739 cm:41739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:25.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 1s(f:72 m:1002 s:0 k:42741 cm:42741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:26.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 2s(f:72 m:2001 s:0 k:43740 cm:43740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:27.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 3s(f:72 m:3000 s:0 k:44739 cm:44739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:28.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 4s(f:72 m:4001 s:0 k:45740 cm:45740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:29.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 5s(f:72 m:5000 s:0 k:46739 cm:46739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:29.857 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:26:29.857 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:26:29.857 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:26:29.857 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:26:29.857 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:26:29.857 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:26:29.857 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:26:29.857 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:26:29.857 15720 15770 Info Unity
2026.09.23 00:26:30.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 6s(f:72 m:6001 s:0 k:47740 cm:47740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:31.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 7s(f:72 m:7000 s:0 k:48739 cm:48739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:32.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 8s(f:72 m:8001 s:0 k:49740 cm:49740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:33.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 9s(f:72 m:9001 s:0 k:50740 cm:50740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:34.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 10s(f:72 m:10001 s:0 k:51740 cm:51740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:35.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 11s(f:72 m:11001 s:0 k:52740 cm:52740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:36.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 12s(f:72 m:12001 s:0 k:53740 cm:53740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:37.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 13s(f:72 m:13001 s:0 k:54740 cm:54740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:38.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 14s(f:72 m:14001 s:0 k:55740 cm:55740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:39.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 15s(f:72 m:15000 s:0 k:56739 cm:56739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:40.641 15720 15975 Debug AudioTrack [audioTrackData][mute] 16s(f:72 m:16005 s:0 k:57744 cm:57744 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:41.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 17s(f:72 m:17000 s:0 k:58739 cm:58739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:42.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 18s(f:72 m:18001 s:0 k:59740 cm:59740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:42.918 15720 15975 Info AudioTrack [audioTrackData] isLongTimeZeroData out of time 60S 21mS
2026.09.23 00:26:43.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 19s(f:72 m:19000 s:0 k:718 cm:60739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:44.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 20s(f:72 m:20001 s:0 k:1719 cm:61740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:45.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 21s(f:72 m:21000 s:0 k:2718 cm:62739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:46.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 22s(f:72 m:22000 s:0 k:3718 cm:63739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:47.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 23s(f:72 m:23000 s:0 k:4718 cm:64739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:48.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 24s(f:72 m:24000 s:0 k:5718 cm:65739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:49.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 25s(f:72 m:25001 s:0 k:6719 cm:66740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:50.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 26s(f:72 m:26002 s:0 k:7720 cm:67741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:51.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 27s(f:72 m:27001 s:0 k:8719 cm:68740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:52.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 28s(f:72 m:28001 s:0 k:9719 cm:69740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:53.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 29s(f:72 m:29000 s:0 k:10718 cm:70739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:54.646 15720 15975 Debug AudioTrack [audioTrackData][mute] 30s(f:72 m:30010 s:0 k:11728 cm:71749 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:55.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 31s(f:72 m:31000 s:0 k:12718 cm:72739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:56.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 32s(f:72 m:32001 s:0 k:13719 cm:73740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:57.635 15720 15975 Debug AudioTrack [audioTrackData][mute] 33s(f:72 m:33000 s:0 k:14718 cm:74739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:58.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 34s(f:72 m:34001 s:0 k:15719 cm:75740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:26:59.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 35s(f:72 m:35000 s:0 k:16718 cm:76739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:00.124 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:27:00.124 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:00.124 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:00.124 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:27:00.124 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:27:00.124 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:00.124 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:27:00.124 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:27:00.124 15720 15770 Info Unity
2026.09.23 00:27:00.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 36s(f:72 m:36000 s:0 k:17718 cm:77739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:01.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 37s(f:72 m:37001 s:0 k:18719 cm:78740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:02.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 38s(f:72 m:38000 s:0 k:19718 cm:79739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:03.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 39s(f:72 m:39000 s:0 k:20718 cm:80739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:04.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 40s(f:72 m:40002 s:0 k:21720 cm:81741 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:05.637 15720 15975 Debug AudioTrack [audioTrackData][mute] 41s(f:72 m:41001 s:0 k:22719 cm:82740 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:06.635 15720 15975 Debug AudioTrack [audioTrackData][mute] 42s(f:72 m:42000 s:0 k:23718 cm:83739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:07.636 15720 15975 Debug AudioTrack [audioTrackData][mute] 43s(f:72 m:43000 s:0 k:24718 cm:84739 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:08.650 15720 15975 Debug AudioTrack [audioTrackData][mute] 44s(f:72 m:44014 s:0 k:25732 cm:85753 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:09.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 45s(f:72 m:45003 s:0 k:26721 cm:86742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:10.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 46s(f:72 m:46003 s:0 k:27721 cm:87742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:11.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 47s(f:72 m:47003 s:0 k:28721 cm:88742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:12.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 48s(f:72 m:48004 s:0 k:29722 cm:89743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:13.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 49s(f:72 m:49003 s:0 k:30721 cm:90742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:14.640 15720 15975 Debug AudioTrack [audioTrackData][mute] 50s(f:72 m:50004 s:0 k:31722 cm:91743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:15.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 51s(f:72 m:51004 s:0 k:32722 cm:92743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:16.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 52s(f:72 m:52003 s:0 k:33721 cm:93742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:17.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 53s(f:72 m:53003 s:0 k:34721 cm:94742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:18.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 54s(f:72 m:54003 s:0 k:35721 cm:95742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:19.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 55s(f:72 m:55003 s:0 k:36721 cm:96742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:20.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 56s(f:72 m:56004 s:0 k:37722 cm:97743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:21.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 57s(f:72 m:57003 s:0 k:38721 cm:98742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:22.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 58s(f:72 m:58003 s:0 k:39721 cm:99742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:23.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 59s(f:72 m:59003 s:0 k:40721 cm:100742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:24.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 60s(f:72 m:60003 s:0 k:41721 cm:101742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:25.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 1s(f:72 m:1000 s:0 k:42721 cm:102742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:26.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 2s(f:72 m:2000 s:0 k:43721 cm:103742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:27.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 3s(f:72 m:3000 s:0 k:44721 cm:104742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:28.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 4s(f:72 m:4000 s:0 k:45721 cm:105742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:29.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 5s(f:72 m:5000 s:0 k:46721 cm:106742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:30.467 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:27:30.467 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:30.467 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:30.467 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:27:30.467 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:27:30.467 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:30.467 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:27:30.467 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:27:30.467 15720 15770 Info Unity
2026.09.23 00:27:30.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 6s(f:72 m:6000 s:0 k:47721 cm:107742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:31.640 15720 15975 Debug AudioTrack [audioTrackData][mute] 7s(f:72 m:7002 s:0 k:48723 cm:108744 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:32.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 8s(f:72 m:8001 s:0 k:49722 cm:109743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:33.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 9s(f:72 m:9001 s:0 k:50722 cm:110743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:34.640 15720 15975 Debug AudioTrack [audioTrackData][mute] 10s(f:72 m:10001 s:0 k:51722 cm:111743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:35.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 11s(f:72 m:11000 s:0 k:52721 cm:112742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:36.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 12s(f:72 m:12000 s:0 k:53721 cm:113742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:37.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 13s(f:72 m:13000 s:0 k:54721 cm:114742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:38.641 15720 15975 Debug AudioTrack [audioTrackData][mute] 14s(f:72 m:14002 s:0 k:55723 cm:115744 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:39.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 15s(f:72 m:15001 s:0 k:56722 cm:116743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:40.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 16s(f:72 m:16000 s:0 k:57721 cm:117742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:41.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 17s(f:72 m:17000 s:0 k:58721 cm:118742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:42.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 18s(f:72 m:18000 s:0 k:59721 cm:119742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:42.920 15720 15975 Info AudioTrack [audioTrackData] isLongTimeZeroData out of time 60S 2mS
2026.09.23 00:27:43.639 15720 15975 Debug AudioTrack [audioTrackData][mute] 19s(f:72 m:19000 s:0 k:719 cm:120742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:44.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 20s(f:72 m:20000 s:0 k:1719 cm:121742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:45.640 15720 15975 Debug AudioTrack [audioTrackData][mute] 21s(f:72 m:21001 s:0 k:2720 cm:122743 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:46.638 15720 15975 Debug AudioTrack [audioTrackData][mute] 22s(f:72 m:22000 s:0 k:3719 cm:123742 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:47.471 15720 15770 Info Unity [WarmBotDriver]: route 1873 waypoints for seed 802058085 fps 60 frames 11234 | grid 64x36 x8 samples | stride 6 (raised) slots 1873 | hits plan 1 route 2+1 verified 1 | repair 1 windows, 3 hypotheses | dashes 1 | ms sweep 28225 plan 1688 verify 22162 repair 4 total 52079
2026.09.23 00:27:47.471 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.471 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.471 15720 15770 Info Unity BH.Services.Root.Services.Bots.WarmBotDriver:LogReport(WarmRuntimeSettings&) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:188)
2026.09.23 00:27:47.471 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:148)
2026.09.23 00:27:47.471 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.471 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.471 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.471 15720 15770 Info Unity 
2026.09.23 00:27:47.474 15720 15770 Info Unity [PlayerService]: LevelStarted
2026.09.23 00:27:47.474 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.474 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.474 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStart() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:521)
2026.09.23 00:27:47.474 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:27:47.474 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:154)
2026.09.23 00:27:47.474 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.474 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.474 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:165)
2026.09.23 00:27:47.474 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.474 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.474 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.474 15720 15770 Info Unity 
2026.09.23 00:27:47.476 15720 15770 Info Unity [ViewManager]: Hide GameResultView
2026.09.23 00:27:47.476 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.476 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.476 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:27:47.476 15720 15770 Info Unity SimpleUITK.ViewManager:InternalHide(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:354)
2026.09.23 00:27:47.476 15720 15770 Info Unity SimpleUITK.ViewManager:Hide(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:204)
2026.09.23 00:27:47.476 15720 15770 Info Unity SimpleUITK.ViewManager:Hide() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:195)
2026.09.23 00:27:47.476 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:27:47.476 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:27:47.476 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:154)
2026.09.23 00:27:47.476 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.476 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.476 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:165)
2026.09.23 00:27:47.476 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.476 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.476 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.476 15720 15770 Info Unity
2026.09.23 00:27:47.478 15720 15770 Info Unity [InframeAvatarService]: Create avatar 2
2026.09.23 00:27:47.478 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.478 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.478 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:CreateAvatar() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:49)
2026.09.23 00:27:47.478 15720 15770 Info Unity BH.Services.Game.Services.GameAvatarService:CreateAvatarWithRun() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/Services/GameAvatarService.cs:94)
2026.09.23 00:27:47.478 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:27:47.478 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Resume() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:477)
2026.09.23 00:27:47.478 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:154)
2026.09.23 00:27:47.478 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.478 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.478 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:165)
2026.09.23 00:27:47.478 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.478 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.478 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.478 15720 15770 Info Unity 
2026.09.23 00:27:47.480 15720 15770 Info Unity [ViewManager]: Show GameView
2026.09.23 00:27:47.480 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.480 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.480 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:27:47.480 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:27:47.480 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:27:47.480 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:27:47.480 15720 15770 Info Unity BH.Services.Game.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:95)
2026.09.23 00:27:47.480 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.480 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.480 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:156)
2026.09.23 00:27:47.480 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.480 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.480 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:165)
2026.09.23 00:27:47.480 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.480 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.480 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.480 15720 15770 Info Unity
2026.09.23 00:27:47.482 15720 15770 Info Unity [LoadingScreenService]: Unloading 111 ms | Reading 7371 ms | Resources 1530 ms | Building 7539 ms | Baking 108070 ms | total 124621 ms
2026.09.23 00:27:47.482 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.482 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Shared.Progress.LoadingScreenService:ReportTimings() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/Progress/LoadingScreenService.cs:281)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Shared.Progress.Session:Dispose() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/Progress/LoadingScreenService.cs:316)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Shared.Progress.LoadingScreenService:EndScreenLoad() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Shared/Progress/LoadingScreenService.cs:183)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Game.<StartAsync>d__11:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:99)
2026.09.23 00:27:47.482 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.482 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Game.<PrepareBotAsync>d__12:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/GameEntryPoint.cs:156)
2026.09.23 00:27:47.482 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.482 15720 15770 Info Unity Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder:SetResult() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/CompilerServices/AsyncUniTaskMethodBuilder.cs:70)
2026.09.23 00:27:47.482 15720 15770 Info Unity BH.Services.Root.Services.Bots.<PrepareAsync>d__29:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs:165)
2026.09.23 00:27:47.482 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:27:47.482 15720 15770 Info Unity Cysharp.Threading.Tasks.YieldPromise:MoveNext() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/UniTask.Delay.cs:292)
2026.09.23 00:27:47.482 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.PlayerLoopRunner:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/PlayerLoopRunner.cs:175)
2026.09.23 00:27:47.482 15720 15770 Info Unity 
2026.09.23 00:27:47.485 15720 15770 Info Unity [UINavigationService]: layer '<none>', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:27:47.485 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:27:47.485 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:27:47.485 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:27:47.485 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:27:47.485 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:27:47.485 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:27:47.485 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:27:47.485 15720 15770 Info Unity 
2026.09.23 00:27:52.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 5s(f:5011 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:27:57.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 10s(f:10011 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:00.777 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:28:00.777 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:28:00.777 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:28:00.777 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:28:00.777 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:28:00.777 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:28:00.777 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:28:00.777 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:28:00.777 15720 15770 Info Unity 
2026.09.23 00:28:02.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 15s(f:15010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:07.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 20s(f:20012 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:12.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 25s(f:25011 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:17.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 30s(f:30010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:22.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 35s(f:35010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:27.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 40s(f:40012 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:31.040 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:28:31.040 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:28:31.040 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:28:31.040 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:28:31.040 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:28:31.040 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:28:31.040 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:28:31.040 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:28:31.040 15720 15770 Info Unity 
2026.09.23 00:28:32.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 45s(f:45010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:37.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 50s(f:50011 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:42.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 55s(f:55010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:47.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 60s(f:60009 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:52.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 5s(f:5001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:28:57.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 10s(f:10001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:01.329 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:29:01.329 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:29:01.329 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:29:01.329 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:29:01.329 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:29:01.329 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:29:01.329 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:29:01.329 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:29:01.329 15720 15770 Info Unity 
2026.09.23 00:29:02.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 15s(f:15000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:07.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 20s(f:20000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:12.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 25s(f:25001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:17.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 30s(f:30001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:22.447 15720 15975 Debug AudioTrack [audioTrackData][fine] 35s(f:35010 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:27.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 40s(f:40000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:31.708 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:29:31.708 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:29:31.708 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:29:31.708 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:29:31.708 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:29:31.708 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:29:31.708 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:29:31.708 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:29:31.708 15720 15770 Info Unity 
2026.09.23 00:29:32.436 15720 15975 Debug AudioTrack [audioTrackData][fine] 45s(f:45000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:37.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 50s(f:50000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:42.437 15720 15975 Debug AudioTrack [audioTrackData][fine] 55s(f:55000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:47.438 15720 15975 Debug AudioTrack [audioTrackData][fine] 60s(f:60002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:52.457 15720 15975 Debug AudioTrack [audioTrackData][fine] 5s(f:5018 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:29:57.456 15720 15975 Debug AudioTrack [audioTrackData][fine] 10s(f:10017 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:00.072 15720 15720 Debug CompatibilityChangeReporter Compat change id reported: 150939131; UID 10794; state: ENABLED
2026.09.23 00:30:02.044 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:30:02.044 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:02.044 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:02.044 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:30:02.044 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:30:02.044 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:30:02.044 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:30:02.044 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:30:02.044 15720 15770 Info Unity 
2026.09.23 00:30:02.442 15720 15975 Debug AudioTrack [audioTrackData][fine] 15s(f:15004 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:04.480 15720 15720 Debug MediaRouter onRestoreRoute() : route=RouteInfo{ name=╨в╨╡╨╗╨╡╤Д╨╛╨╜, description=null, status=null, category=RouteCategory{ name=╨б╨╕╤Б╤В╨╡╨╝╨░ types=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO  groupable=false }, supportedTypes=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO , presentationDisplay=null }
2026.09.23 00:30:04.480 15720 15720 Verbose MediaRouter Selecting route: RouteInfo{ name=╨в╨╡╨╗╨╡╤Д╨╛╨╜, description=null, status=null, category=RouteCategory{ name=╨б╨╕╤Б╤В╨╡╨╝╨░ types=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO  groupable=false }, supportedTypes=ROUTE_TYPE_LIVE_AUDIO ROUTE_TYPE_LIVE_VIDEO , presentationDisplay=null }
2026.09.23 00:30:07.441 15720 15975 Debug AudioTrack [audioTrackData][fine] 20s(f:20002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:12.440 15720 15975 Debug AudioTrack [audioTrackData][fine] 25s(f:25002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:17.441 15720 15975 Debug AudioTrack [audioTrackData][fine] 30s(f:30002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:22.440 15720 15975 Debug AudioTrack [audioTrackData][fine] 35s(f:35002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:27.440 15720 15975 Debug AudioTrack [audioTrackData][fine] 40s(f:40002 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:32.326 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:30:32.326 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:32.326 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:32.326 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:30:32.326 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:30:32.326 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:30:32.326 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:30:32.326 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:30:32.326 15720 15770 Info Unity 
2026.09.23 00:30:32.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 45s(f:45001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:37.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 50s(f:50001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:42.440 15720 15975 Debug AudioTrack [audioTrackData][fine] 55s(f:55001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:47.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 60s(f:60001 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:52.439 15720 15975 Debug AudioTrack [audioTrackData][fine] 5s(f:5000 m:22861 s:0 k:0 cm:0 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:54.270 15720 15975 Debug AudioTrack [audioTrackData][mute] 23s(f:6681 m:23010 s:0 k:149 cm:149 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:54.688 15720 15770 Info Unity [PlayerService]: LevelStopped
2026.09.23 00:30:54.688 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.688 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.688 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:ObserveStop() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:530)
2026.09.23 00:30:54.688 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:302)
2026.09.23 00:30:54.688 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:30:54.688 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:30:54.688 15720 15770 Info Unity 
2026.09.23 00:30:54.689 15720 15770 Info Unity [ViewManager]: Hide GameView
2026.09.23 00:30:54.689 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.689 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.689 15720 15770 Info Unity SimpleUITK.ViewManager:HideForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:415)
2026.09.23 00:30:54.689 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:324)
2026.09.23 00:30:54.689 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:30:54.689 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:30:54.689 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:30:54.689 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:302)
2026.09.23 00:30:54.689 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:30:54.689 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:30:54.689 15720 15770 Info Unity
2026.09.23 00:30:54.692 15720 15770 Info Unity [ViewManager]: Show GameResultView
2026.09.23 00:30:54.692 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.692 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.692 15720 15770 Info Unity SimpleUITK.ViewManager:ShowForce(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:406)
2026.09.23 00:30:54.692 15720 15770 Info Unity SimpleUITK.ViewManager:InternalShow(View) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:331)
2026.09.23 00:30:54.692 15720 15770 Info Unity SimpleUITK.ViewManager:Show(Type) (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:191)
2026.09.23 00:30:54.692 15720 15770 Info Unity SimpleUITK.ViewManager:Show() (at C:/Projects/Unity/Bullet Hero/Assets/Plugins/SimpleUITK/ViewManager.cs:182)
2026.09.23 00:30:54.692 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:30:54.692 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:302)
2026.09.23 00:30:54.692 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:30:54.692 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:30:54.692 15720 15770 Info Unity 
2026.09.23 00:30:54.699 15720 15770 Info Unity [InframeAvatarService]: Destroy avatar 2
2026.09.23 00:30:54.699 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.699 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.699 15720 15770 Info Unity BH.Services.Root.Services.InframeAvatarService:DestroyAvatar(Int32) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/InframeAvatarService.cs:58)
2026.09.23 00:30:54.699 15720 15770 Info Unity BH.Services.Game.Services.GameAvatarService:DestroyAvatarNow() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Game/Services/GameAvatarService.cs:116)
2026.09.23 00:30:54.699 15720 15770 Info Unity UniRx.InternalUtil.ListObserver`1:OnNext(T) (at ./Library/PackageCache/com.neuecc.unirx@31ee62cbf28c/InternalUtil/ListObserver.cs:39)
2026.09.23 00:30:54.699 15720 15770 Info Unity BH.Services.Root.Services.PlayerService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/PlayerService.cs:302)
2026.09.23 00:30:54.699 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:30:54.699 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:30:54.699 15720 15770 Info Unity
2026.09.23 00:30:54.702 15720 15770 Info Unity [UINavigationService]: layer 'game-result-screen', focus target '<none>', 0 field(s) excluded, 0 tab header(s) included
2026.09.23 00:30:54.702 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.702 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.702 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:30:54.702 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:ResolveLayer() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:330)
2026.09.23 00:30:54.702 15720 15770 Info Unity BH.Services.Root.Services.UINavigationService:Tick() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Services/Root/Services/UINavigationService.cs:218)
2026.09.23 00:30:54.702 15720 15770 Info Unity VContainer.Unity.TickableLoopItem:MoveNext() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopItem.cs:171)
2026.09.23 00:30:54.702 15720 15770 Info Unity VContainer.Unity.PlayerLoopRunner:Run() (at ./Library/PackageCache/jp.hadashikick.vcontainer@c1460d42dff7/Runtime/Unity/PlayerLoopRunner.cs:34)
2026.09.23 00:30:54.702 15720 15770 Info Unity
2026.09.23 00:30:54.717 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:30:54.717 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.717 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.717 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:30:54.717 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:30:54.717 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:30:54.717 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:30:54.717 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:30:54.717 15720 15770 Info Unity
2026.09.23 00:30:54.735 15720 15770 Info Unity [FileLoaderService]: Save LevelStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/18df5f61-3aa4-4812-bf69-d357f2201bc3.json
2026.09.23 00:30:54.735 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:30:54.735 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:30:54.735 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:30:54.735 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:30:54.735 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:30:54.735 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:30:54.735 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:30:54.735 15720 15770 Info Unity
2026.09.23 00:30:55.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 24s(f:6681 m:24000 s:0 k:1139 cm:1139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:56.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 25s(f:6681 m:25000 s:0 k:2139 cm:2139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:57.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 26s(f:6681 m:26000 s:0 k:3139 cm:3139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:58.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 27s(f:6681 m:27000 s:0 k:4139 cm:4139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:30:59.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 28s(f:6681 m:28000 s:0 k:5139 cm:5139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:00.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 29s(f:6681 m:29000 s:0 k:6139 cm:6139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:01.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 30s(f:6681 m:30000 s:0 k:7139 cm:7139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:02.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 31s(f:6681 m:31001 s:0 k:8140 cm:8140 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:02.625 15720 15770 Info Unity [FileLoaderService]: Save GameStatistics at /storage/emulated/0/Android/data/com.vertoker.BulletHero/files/stats/statistics.json
2026.09.23 00:31:02.625 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log_Injected(LogType, LogOption, ManagedSpanWrapper&, IntPtr)
2026.09.23 00:31:02.625 15720 15770 Info Unity UnityEngine.DebugLogHandler:Internal_Log(LogType, LogOption, String, Object)
2026.09.23 00:31:02.625 15720 15770 Info Unity BH.Shared.Logging.BHLogger:Log(Object, Object, String, String) (at C:/Projects/Unity/Bullet Hero/Assets/Code/Shared/Logging/BHLogger.cs:127)
2026.09.23 00:31:02.625 15720 15770 Info Unity BH.Core.Services.<SaveAtomic>d__12`1:MoveNext() (at C:/Projects/Unity/Bullet Hero/Assets/Code/Core/Services/FileLoaderService.cs:164)
2026.09.23 00:31:02.625 15720 15770 Info Unity System.Action`1:Invoke(T) (at <no-source>:1)
2026.09.23 00:31:02.625 15720 15770 Info Unity System.Action:Invoke() (at <no-source>:1)
2026.09.23 00:31:02.625 15720 15770 Info Unity Cysharp.Threading.Tasks.Internal.ContinuationQueue:RunCore() (at ./Library/PackageCache/com.cysharp.unitask@dc216dc4183d/Runtime/Internal/ContinuationQueue.cs:194)
2026.09.23 00:31:02.625 15720 15770 Info Unity
2026.09.23 00:31:03.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 32s(f:6681 m:32000 s:0 k:9139 cm:9139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:04.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 33s(f:6681 m:33000 s:0 k:10139 cm:10139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:05.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 34s(f:6681 m:34019 s:0 k:11158 cm:11158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:06.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 35s(f:6681 m:35000 s:0 k:12139 cm:12139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:07.280 15720 15975 Debug AudioTrack [audioTrackData][mute] 36s(f:6681 m:36020 s:0 k:13159 cm:13159 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:08.270 15720 15975 Debug AudioTrack [audioTrackData][mute] 37s(f:6681 m:37010 s:0 k:14149 cm:14149 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:09.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 38s(f:6681 m:38000 s:0 k:15139 cm:15139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:10.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 39s(f:6681 m:39020 s:0 k:16159 cm:16159 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:11.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 40s(f:6681 m:40000 s:0 k:17139 cm:17139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:12.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 41s(f:6681 m:41019 s:0 k:18158 cm:18158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:13.280 15720 15975 Debug AudioTrack [audioTrackData][mute] 42s(f:6681 m:42020 s:0 k:19159 cm:19159 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:14.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 43s(f:6681 m:43019 s:0 k:20158 cm:20158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:15.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 44s(f:6681 m:44000 s:0 k:21139 cm:21139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:16.260 15720 15975 Debug AudioTrack [audioTrackData][mute] 45s(f:6681 m:45000 s:0 k:22139 cm:22139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:17.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 46s(f:6681 m:46020 s:0 k:23159 cm:23159 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:18.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 47s(f:6681 m:47019 s:0 k:24158 cm:24158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:19.259 15720 15975 Debug AudioTrack [audioTrackData][mute] 48s(f:6681 m:48000 s:0 k:25139 cm:25139 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:20.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 49s(f:6681 m:49019 s:0 k:26158 cm:26158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:21.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 50s(f:6681 m:50019 s:0 k:27158 cm:27158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:22.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 51s(f:6681 m:51019 s:0 k:28158 cm:28158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:23.279 15720 15975 Debug AudioTrack [audioTrackData][mute] 52s(f:6681 m:52019 s:0 k:29158 cm:29158 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
2026.09.23 00:31:24.261 15720 15975 Debug AudioTrack [audioTrackData][mute] 53s(f:6681 m:53001 s:0 k:30140 cm:30140 cs:0) : pid 15720 uid 10794 sessionId 54833 sr 24000 ch 2 fmt 5
