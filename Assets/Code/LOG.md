PS C:\Users\vertoker\source\repos> Get-CimInstance Win32_Process |
>>   Where-Object { $_.ExecutablePath -like '*Bullet Hero*' -or $_.Name -match 'Unity|gameoverlay|steam' } |
>>   Select-Object ProcessId, ParentProcessId, Name, CommandLine |
>>   Format-Table -AutoSize -Wrap

ProcessId ParentProcessId Name                       CommandLine
--------- --------------- ----                       -----------
     1148           10124 Unity Hub.exe              "C:\Program Files\Unity Hub\Unity Hub.exe"
    17668            1148 Unity Hub.exe              "C:\Program Files\Unity Hub\Unity Hub.exe" --type=crashpad-handler
                                                      --user-data-dir=C:\Users\vertoker\AppData\Roaming\UnityHub /prefe
                                                     tch:4 --no-rate-limit --monitor-self-annotation=ptype=crashpad-han
                                                     dler --database=C:\Users\vertoker\AppData\Roaming\UnityHub\Crashpa
                                                     d --url=https://f.a.k/e --annotation=_productName=UnityHub --annot
                                                     ation=_version=3.21.1 --annotation=plat=Win64 --annotation=prod=El
                                                     ectron --annotation=ver=43.5.0 --initial-client-data=0x61c,0x614,0
                                                     x620,0x618,0x624,0x7ff719ef2bb8,0x7ff719ef2bc8,0x7ff719ef2bd8
    10092            1148 Unity Hub.exe              "C:\Program Files\Unity Hub\Unity Hub.exe" --type=gpu-process --us
                                                     er-data-dir="C:\Users\vertoker\AppData\Roaming\UnityHub" --gpu-pre
                                                     ferences=UAAAAAAAAADgAAAEAAAAAAAAAAAAAGAAOAAAAAAAAAABAAAAAAAAAAAAA
                                                     AAAAAAAAgAAAAAAAAAAAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAIAAAAAAAAAAgAAAA
                                                     AAAAACAAAAAAAAAA= --field-trial-handle=1924,i,8187194994327375082,
                                                     17318080727714998960,262144 --enable-features=DocumentPolicyInclud
                                                     eJSCallStacksInCrashReports,PdfUseShowSaveFilePicker --disable-fea
                                                     tures=DropInputEventsWhilePaintHolding,LocalNetworkAccessChecks,Ne
                                                     tworkServiceSandbox,ScreenAIOCREnabled,SpareRendererForSitePerProc
                                                     ess,TraceSiteInstanceGetProcessCreation --variations-seed-version
                                                     --pseudonymization-salt-handle=1928,i,5654344169226816418,13042436
                                                     670937426704,4 --trace-process-track-uuid=3190708988185955192 --mo
                                                     jo-platform-channel-handle=1920 /prefetch:2
    13028            1148 Unity Hub.exe              "C:\Program Files\Unity Hub\Unity Hub.exe" --type=utility --utilit
                                                     y-sub-type=network.mojom.NetworkService --lang=ru --service-sandbo
                                                     x-type=none --user-data-dir="C:\Users\vertoker\AppData\Roaming\Uni
                                                     tyHub" --standard-schemes=localasset --secure-schemes=sentry-ipc -
                                                     -bypasscsp-schemes=localasset,sentry-ipc --cors-schemes=localasset
                                                     ,sentry-ipc --fetch-schemes=localasset,sentry-ipc --field-trial-ha
                                                     ndle=1924,i,8187194994327375082,17318080727714998960,262144 --enab
                                                     le-features=DocumentPolicyIncludeJSCallStacksInCrashReports,PdfUse
                                                     ShowSaveFilePicker --disable-features=DropInputEventsWhilePaintHol
                                                     ding,LocalNetworkAccessChecks,NetworkServiceSandbox,ScreenAIOCREna
                                                     bled,SpareRendererForSitePerProcess,TraceSiteInstanceGetProcessCre
                                                     ation --variations-seed-version --pseudonymization-salt-handle=192
                                                     8,i,5654344169226816418,13042436670937426704,4 --trace-process-tra
                                                     ck-uuid=3190708989122997041 --mojo-platform-channel-handle=2180 /p
                                                     refetch:11
     3064            1148 Unity.Licensing.Client.exe "C:\Program Files\Unity Hub\UnityLicensingClient_V1\Unity.Licensin
                                                     g.Client.exe" --namedPipe Unity-LicenseClient-vertoker --cloudEnvi
                                                     ronment production
    50240            1148 Unity.exe                  C:\Unity\Editor\6000.3.5f2\Editor\Unity.exe -projectpath C:\Projec
                                                     ts\AITW_Game\aitw -acceptSoftwareTermsForThisRunOnly -useHub -hubI
                                                     PC -cloudEnvironment production -licensingIpc LicenseClient-vertok
                                                     er -hubSessionId 33e39371-a18f-4e3f-a7b8-5fe133afc9f9 -accessToken
                                                      uC1oeZX4DszEkrA0SefEgR2hhCF2H6jTdHzHucgSaIo009f
    46016           50240 UnityCrashHandler64.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityCrashHandler64.
                                                     exe" --attach 50240 3044980428800
    34092           50240 UnityPackageManager.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Resources\PackageManager\S
                                                     erver\UnityPackageManager.exe" "-s" "50240" "-ipc" "-ipc-path" "Un
                                                     ity-Upm-50240" "-l" "2"
    50284           50240 Unity.ILPP.Runner.exe      "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\BuildPipeline\Compil
                                                     ation\Unity.ILPP.Runner\Unity.ILPP.Runner.exe" "unity-ilpp-c9c84c4
                                                     d2191223952a752ca1a89c88d" "-name" "ILPP"
    27672           50240 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "50240" "50284"
    24664            1148 Unity.exe                  C:\Unity\Editor\6000.6.0f1\Editor\Unity.exe -projectpath "C:\Proje
                                                     cts\Unity\Bullet Hero" -acceptSoftwareTermsForThisRunOnly -useHub
                                                     -hubIPC -cloudEnvironment production -licensingIpc LicenseClient-v
                                                     ertoker -hubSessionId 33e39371-a18f-4e3f-a7b8-5fe133afc9f9 -access
                                                     Token uC1oeZX4DszEkrA0SefEgR2hhCF2H6jTdHzHucgSaIo009f
    52792           24664 UnityPackageManager.exe    "C:\Unity\Editor\6000.6.0f1\Editor\Data\Resources\PackageManager\S
                                                     erver\UnityPackageManager.exe" "server" "-s" "24664" "--ipc-path"
                                                     "Unity-Upm-24664" "-l" "2" "--log-file" "C:\Projects\Unity\Bullet
                                                     Hero/Logs/upm.log"
    25544           24664 Unity.DataStore.exe        "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\Unity.DataStore.exe"
                                                      "--memory-size" "1073741824" "--shared-postfix" "897f7d65e3ccbcb6
                                                     83822e656c2b6bed" "--working-directory" "Library/DataStore" "--sil
                                                     ent-console" "--shutdown-grace" "0" "--client-process-check" "0" "
                                                     --uds-log-file" "C:/Projects/Unity/Bullet Hero/Logs/UDS-Service.lo
                                                     g" "--debug-log" "2" "-name" "Unity.DataStore"
    47940           24664 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "24664" "25544"
    43884           24664 UnityAutoQuitter.exe       "C:/Unity/Editor/6000.6.0f1/Editor/Data/Tools\UnityAutoQuitter" 24
                                                     664 53492
     9436           24664 Unity.ILPP.Runner.exe      "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\BuildPipeline\Compil
                                                     ation\Unity.ILPP.Runner\Unity.ILPP.Runner.exe" "unity-ilpp-29edf47
                                                     9b5a870884bf94c39a05c06e6"
    34528           24664 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "24664" "9436"
    27216           24664 Unity.exe                  "C:\Unity\Editor\6000.6.0f1\Editor\Unity.exe" "-adb2" "-batchMode"
                                                      "-noUpm" "-name" "AssetImportWorkerHW0" "-projectPath" "C:/Projec
                                                     ts/Unity/Bullet Hero" "-logFile" "Logs/AssetImportWorkerHW0.log" "
                                                     -srvPort" "56471" "-parentPid" "24664" "-analyticsCloudUserId" "an
                                                     onymous" "-analyticsLocalProjectId" "f51e0754aa68def4f847423d4e936
                                                     a09" "-editorAnalyticsEnabled" "0" "-cbmEditorLicense" "3deb8ed309
                                                     f3cac605f96c99f3b6d1b9a0cd13dc" "-cbmMachineId" "QoE1GSDDZMDSdEN8O
                                                     172q8sObUg=" "-licensingIpc" "LicenseClient-vertoker" "-noDiagnost
                                                     icSwitchPersistentStore" "-job-worker-count" "7" "-background-job-
                                                     worker-count" "8" "-asset-garbage-collectors" "1" "-force-d3d12" "
                                                     -name" "AssetImport"
    43532           24664 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "24664" "27216"
    44800           24664 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.6.0f1/Editor/Data" "./Logs/shadercompil
                                                     er-UnityShaderCompiler.exe-0.log" "0" "-local-ipc-stream=ShaderCom
                                                     pilerIPC-24664-19696" "C:/Unity/Editor/6000.6.0f1/Editor/Data/Play
                                                     backEngines"
    53112           50240 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.3.5f2/Editor/Data" "./Logs/shadercompil
                                                     er-UnityShaderCompiler.exe-0.log" "0" "-local-ipc-stream=ShaderCom
                                                     pilerIPC-50240-23164" "C:/Unity/Editor/6000.3.5f2/Editor/Data/Play
                                                     backEngines"
    34156           39692 mcp-for-unity.exe          "C:\Users\vertoker\AppData\Local\uv\cache\archive-v0\kXD84N_VIS3jU
                                                     sXn\Scripts\mcp-for-unity.exe" --transport http --http-url http://
                                                     127.0.0.1:2468 --project-scoped-tools --pidfile "C:\Projects\Unity
                                                     \Bullet Hero\Library\MCPForUnity\RunState\mcp_http_2468.pid" --uni
                                                     ty-instance-token 857750b0f69e4b148270957c12fd51f4
    27284           27216 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.6.0f1/Editor/Data" "./Logs/shadercompil
                                                     er-AssetImportWorkerHW0-0.log" "0" "-local-ipc-stream=ShaderCompil
                                                     erIPC-27216-42492" "C:/Unity/Editor/6000.6.0f1/Editor/Data/Playbac
                                                     kEngines"
    45252           50240 Unity.exe                  "C:\Unity\Editor\6000.3.5f2\Editor\Unity.exe" "-adb2" "-batchMode"
                                                      "-noUpm" "-name" "AssetImportWorker1" "-projectPath" "C:/Projects
                                                     /AITW_Game/aitw" "-logFile" "Logs/AssetImportWorker1.log" "-srvPor
                                                     t" "56466" "-licensingIpc" "LicenseClient-vertoker" "-job-worker-c
                                                     ount" "7" "-background-job-worker-count" "8" "-gc-helper-count" "1
                                                     " "-name" "AssetImport"
      420           50240 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "50240" "45252"
    31108           50240 Unity.exe                  "C:\Unity\Editor\6000.3.5f2\Editor\Unity.exe" "-adb2" "-batchMode"
                                                      "-noUpm" "-name" "AssetImportWorker2" "-projectPath" "C:/Projects
                                                     /AITW_Game/aitw" "-logFile" "Logs/AssetImportWorker2.log" "-srvPor
                                                     t" "56466" "-licensingIpc" "LicenseClient-vertoker" "-job-worker-c
                                                     ount" "7" "-background-job-worker-count" "8" "-gc-helper-count" "1
                                                     " "-name" "AssetImport"
    49664           50240 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "50240" "31108"
    45248           45252 UnityCrashHandler64.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityCrashHandler64.
                                                     exe" --attach 45252 2257454829568
    45260           31108 UnityCrashHandler64.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityCrashHandler64.
                                                     exe" --attach 31108 2422904328192
    40964           45252 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.3.5f2/Editor/Data" "./Logs/shadercompil
                                                     er-AssetImportWorker1-0.log" "0" "-local-ipc-stream=ShaderCompiler
                                                     IPC-45252-39776" "C:/Unity/Editor/6000.3.5f2/Editor/Data/PlaybackE
                                                     ngines"
    40940           31108 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.3.5f2\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.3.5f2/Editor/Data" "./Logs/shadercompil
                                                     er-AssetImportWorker2-0.log" "0" "-local-ipc-stream=ShaderCompiler
                                                     IPC-31108-40684" "C:/Unity/Editor/6000.3.5f2/Editor/Data/PlaybackE
                                                     ngines"
    50568            1148 Unity Hub.exe              "C:\Program Files\Unity Hub\Unity Hub.exe" --type=renderer --user-
                                                     data-dir="C:\Users\vertoker\AppData\Roaming\UnityHub" --standard-s
                                                     chemes=localasset --secure-schemes=sentry-ipc --bypasscsp-schemes=
                                                     localasset,sentry-ipc --cors-schemes=localasset,sentry-ipc --fetch
                                                     -schemes=localasset,sentry-ipc --app-user-model-id=com.unity3d.uni
                                                     tyhub --app-path="C:\Program Files\Unity Hub\resources\app.asar" -
                                                     -enable-sandbox --video-capture-use-gpu-memory-buffer --lang=ru --
                                                     device-scale-factor=1 --num-raster-threads=4 --enable-main-frame-b
                                                     efore-activation --renderer-client-id=4 --time-ticks-at-unix-epoch
                                                     =-1788851379114751 --launch-time-ticks=111510994211 --field-trial-
                                                     handle=1924,i,8187194994327375082,17318080727714998960,262144 --en
                                                     able-features=DocumentPolicyIncludeJSCallStacksInCrashReports,PdfU
                                                     seShowSaveFilePicker --disable-features=DropInputEventsWhilePaintH
                                                     olding,LocalNetworkAccessChecks,NetworkServiceSandbox,ScreenAIOCRE
                                                     nabled,SpareRendererForSitePerProcess,TraceSiteInstanceGetProcessC
                                                     reation --variations-seed-version --pseudonymization-salt-handle=1
                                                     928,i,5654344169226816418,13042436670937426704,4 --trace-process-t
                                                     rack-uuid=3190708990060038890 --mojo-platform-channel-handle=2716
                                                     --hub-startup-projects="[{\"title\":\"aitw\",\"lastModified\":1787
                                                     552986838,\"isCustomEditor\":false,\"path\":\"C:\\Projects\\AITW_G
                                                     ame\\aitw\",\"containingFolderPath\":\"C:\\Projects\\AITW_Game\",\
                                                     "version\":\"6000.3.5f2\",\"architecture\":\"x86_64\",\"changeset\
                                                     ":\"3fa8bc678cb0\",\"isFavorite\":false,\"localProjectId\":\"5e1af
                                                     499eecb31145a9f5022396321cd\",\"cloudEnabled\":true,\"vcsConfigura
                                                     tionPath\":\"C:\\Projects\\AITW_Game\\aitw\\.git\\config\",\"hasCu
                                                     stomDisplayName\":false,\"buildTarget\":\"StandaloneWindows64\",\"
                                                     renderPipeline\":\"HDRP\"},{\"title\":\"Bullet Hero\",\"lastModifi
                                                     ed\":1787512000240,\"isCustomEditor\":false,\"path\":\"C:\\Project
                                                     s\\Unity\\Bullet Hero\",\"containingFolderPath\":\"C:\\Projects\\U
                                                     nity\",\"version\":\"6000.5.3f1\",\"architecture\":\"x86_64\",\"ch
                                                     angeset\":\"c2eb47b3a2a9\",\"isFavorite\":false,\"genesisOrgId\":\
                                                     "10170533344787\",\"localProjectId\":\"f51e0754aa68def4f847423d4e9
                                                     36a09\",\"cloudEnabled\":true,\"organizationName\":\"vertoker\",\"
                                                     repositoryName\":\"bullet-hero\",\"vcsConfigurationPath\":\"C:\\Pr
                                                     ojects\\Unity\\Bullet Hero\\.git\\config\",\"vcsProvider\":\"githu
                                                     b\",\"hasCustomDisplayName\":false,\"buildTarget\":\"Android\",\"r
                                                     enderPipeline\":\"URP\"},{\"title\":\"Demo\",\"lastModified\":1787
                                                     041466813,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Unity\
                                                     \GOAP\\Demo\",\"containingFolderPath\":\"D:\\Projects\\Unity\\GOAP
                                                     \",\"version\":\"2022.3.62f3\",\"architecture\":\"x86_64\",\"chang
                                                     eset\":\"96770f904ca7\",\"isFavorite\":false,\"localProjectId\":\"
                                                     474e094f32293e649933e9abf92826bf\",\"cloudEnabled\":true,\"organiz
                                                     ationName\":\"crashkonijn\",\"repositoryName\":\"GOAP\",\"projectP
                                                     athInsideRepository\":\"Demo\",\"vcsConfigurationPath\":\"D:\\Proj
                                                     ects\\Unity\\GOAP\\.git\\config\",\"vcsProvider\":\"github\",\"has
                                                     CustomDisplayName\":false,\"buildTarget\":\"StandaloneWindows64\",
                                                     \"renderPipeline\":\"BUILT_IN\"},{\"title\":\"AssemblyBuilder\",\"
                                                     lastModified\":1786984435392,\"isCustomEditor\":false,\"path\":\"D
                                                     :\\Projects\\Unity\\AssemblyBuilder\",\"containingFolderPath\":\"D
                                                     :\\Projects\\Unity\",\"version\":\"6000.5.3f1\",\"architecture\":\
                                                     "x86_64\",\"changeset\":\"c2eb47b3a2a9\",\"isFavorite\":false,\"lo
                                                     calProjectId\":\"358c7eda5ba04c0449326b472b875454\",\"cloudEnabled
                                                     \":true,\"organizationName\":\"vertoker\",\"repositoryName\":\"ass
                                                     emblybuilder\",\"vcsConfigurationPath\":\"D:\\Projects\\Unity\\Ass
                                                     emblyBuilder\\.git\\config\",\"vcsProvider\":\"github\",\"hasCusto
                                                     mDisplayName\":false,\"buildTarget\":\"StandaloneWindows64\",\"ren
                                                     derPipeline\":\"URP\"},{\"title\":\"ECSGalaxySample\",\"lastModifi
                                                     ed\":1786953748294,\"isCustomEditor\":false,\"path\":\"D:\\Project
                                                     s\\Unity\\ECSGalaxySample\",\"containingFolderPath\":\"D:\\Project
                                                     s\\Unity\",\"version\":\"6000.3.9f1\",\"architecture\":\"x86_64\",
                                                     \"changeset\":\"7a9955a4f2fa\",\"isFavorite\":false,\"cloudProject
                                                     Id\":\"7e1c8be8-aed4-44b4-972d-19ac052810f2\",\"organizationId\":\
                                                     "dots-samples\",\"localProjectId\":\"2446529db0da8b74cb7a62a4a7d8a
                                                     108\",\"cloudEnabled\":true,\"projectName\":\"GalaxyGame\",\"organ
                                                     izationName\":\"Unity-Technologies\",\"repositoryName\":\"ECSGalax
                                                     ySample\",\"vcsConfigurationPath\":\"D:\\Projects\\Unity\\ECSGalax
                                                     ySample\\.git\\config\",\"vcsProvider\":\"github\",\"hasCustomDisp
                                                     layName\":false,\"buildTarget\":\"StandaloneWindows64\",\"renderPi
                                                     peline\":\"URP\"},{\"title\":\"GOAP Testfield\",\"lastModified\":1
                                                     786615585801,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Uni
                                                     ty\\GOAP Testfield\",\"containingFolderPath\":\"D:\\Projects\\Unit
                                                     y\",\"version\":\"6000.3.5f2\",\"architecture\":\"x86_64\",\"chang
                                                     eset\":\"3fa8bc678cb0\",\"isFavorite\":false,\"genesisOrgId\":\"10
                                                     170533344787\",\"cloudProjectId\":\"d97e500e-521f-47ce-92aa-c9e2f0
                                                     49baa5\",\"organizationId\":\"10170533344787\",\"localProjectId\":
                                                     \"467bda9b38d1e4c4f9a5710cd52de7c0\",\"cloudEnabled\":true,\"proje
                                                     ctName\":\"GOAP Testfield\",\"hasCustomDisplayName\":false,\"build
                                                     Target\":\"StandaloneWindows64\",\"renderPipeline\":\"URP\"},{\"ti
                                                     tle\":\"VisualEffectGraph-Samples\",\"lastModified\":1785926400103
                                                     ,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Unity\\VisualEf
                                                     fectGraph-Samples\",\"containingFolderPath\":\"D:\\Projects\\Unity
                                                     \",\"version\":\"6000.3.9f1\",\"architecture\":\"x86_64\",\"change
                                                     set\":\"7a9955a4f2fa\",\"isFavorite\":false,\"localProjectId\":\"a
                                                     0838fe427dbc784da36eb78b2fd44d8\",\"cloudEnabled\":true,\"organiza
                                                     tionName\":\"Unity-Technologies\",\"repositoryName\":\"VisualEffec
                                                     tGraph-Samples\",\"vcsConfigurationPath\":\"D:\\Projects\\Unity\\V
                                                     isualEffectGraph-Samples\\.git\\config\",\"vcsProvider\":\"github\
                                                     ",\"hasCustomDisplayName\":false,\"buildTarget\":\"StandaloneWindo
                                                     ws64\",\"renderPipeline\":\"Unknown\"},{\"title\":\"Bullet Hero Le
                                                     gacy 2\",\"lastModified\":1783173252523,\"isCustomEditor\":false,\
                                                     "path\":\"D:\\Projects\\Unity\\Bullet Hero Legacy 2\",\"containing
                                                     FolderPath\":\"D:\\Projects\\Unity\",\"version\":\"2020.3.49f1\",\
                                                     "architecture\":\"x86_64\",\"changeset\":\"18249dd5551b\",\"isFavo
                                                     rite\":false,\"localProjectId\":\"b372e96ed92a43e4687d3026efac5e0f
                                                     \",\"cloudEnabled\":true,\"organizationName\":\"vertoker\",\"repos
                                                     itoryName\":\"bullet-hero\",\"vcsConfigurationPath\":\"D:\\Project
                                                     s\\Unity\\Bullet Hero Legacy 2\\.git\\config\",\"vcsProvider\":\"g
                                                     ithub\",\"hasCustomDisplayName\":false,\"buildTarget\":\"Standalon
                                                     eWindows64\",\"renderPipeline\":\"BUILT_IN\"},{\"title\":\"zombie-
                                                     game-client\",\"lastModified\":1782127913672,\"isCustomEditor\":fa
                                                     lse,\"path\":\"C:\\Projects\\AppFox\\zombie-game-client\",\"contai
                                                     ningFolderPath\":\"C:\\Projects\\AppFox\",\"version\":\"6000.2.6f2
                                                     \",\"architecture\":\"x86_64\",\"changeset\":\"4a4dcaec6541\",\"is
                                                     Favorite\":false,\"localProjectId\":\"db5b7b17926fcc3439f95d327898
                                                     d320\",\"cloudEnabled\":true,\"vcsConfigurationPath\":\"C:\\Projec
                                                     ts\\AppFox\\zombie-game-client\\.git\\config\",\"hasCustomDisplayN
                                                     ame\":false,\"buildTarget\":\"StandaloneWindows64\",\"renderPipeli
                                                     ne\":\"Unknown\"},{\"title\":\"QuizU - A UI toolkit sample\",\"las
                                                     tModified\":1781525745597,\"isCustomEditor\":false,\"path\":\"D:\\
                                                     Projects\\Unity\\QuizU - A UI toolkit sample\",\"containingFolderP
                                                     ath\":\"D:\\Projects\\Unity\",\"version\":\"6000.4.2f1\",\"archite
                                                     cture\":\"x86_64\",\"changeset\":\"7a4c1aeef971\",\"isFavorite\":f
                                                     alse,\"genesisOrgId\":\"10170533344787\",\"cloudProjectId\":\"0162
                                                     f7d3-131d-487a-9ddc-dc828e60bd32\",\"organizationId\":\"1017053334
                                                     4787\",\"localProjectId\":\"1e8651c823a514d45b08f98852092a90\",\"c
                                                     loudEnabled\":true,\"projectName\":\"QuizU - A UI toolkit sample 2
                                                     026-05-15_20-48-45\",\"hasCustomDisplayName\":false,\"buildTarget\
                                                     ":\"StandaloneWindows64\",\"renderPipeline\":\"Unknown\"},{\"title
                                                     \":\"Dragon Crushers\",\"lastModified\":1778911815455,\"isCustomEd
                                                     itor\":false,\"path\":\"D:\\Projects\\Unity\\Dragon Crushers\",\"c
                                                     ontainingFolderPath\":\"D:\\Projects\\Unity\",\"version\":\"6000.4
                                                     .2f1\",\"architecture\":\"x86_64\",\"changeset\":\"7a4c1aeef971\",
                                                     \"isFavorite\":false,\"genesisOrgId\":\"10170533344787\",\"cloudPr
                                                     ojectId\":\"ca2de4b6-4461-412b-812b-e53c088902fb\",\"organizationI
                                                     d\":\"10170533344787\",\"localProjectId\":\"f99380de86c6cfe47b132c
                                                     575abcf1a8\",\"cloudEnabled\":true,\"projectName\":\"Dragon Crushe
                                                     rs\",\"hasCustomDisplayName\":false,\"buildTarget\":\"StandaloneWi
                                                     ndows64\",\"renderPipeline\":\"Unknown\"},{\"title\":\"UniText Bug
                                                     field\",\"lastModified\":1777537654771,\"isCustomEditor\":false,\"
                                                     path\":\"D:\\Projects\\Unity\\UniText Bugfield\",\"containingFolde
                                                     rPath\":\"D:\\Projects\\Unity\",\"version\":\"6000.4.2f1\",\"archi
                                                     tecture\":\"x86_64\",\"changeset\":\"7a4c1aeef971\",\"isFavorite\"
                                                     :false,\"genesisOrgId\":\"10170533344787\",\"organizationId\":\"10
                                                     170533344787\",\"localProjectId\":\"806479e0a9dc0074d996eadf42da31
                                                     4d\",\"cloudEnabled\":true,\"hasCustomDisplayName\":false,\"buildT
                                                     arget\":\"Android\",\"renderPipeline\":\"URP\"},{\"title\":\"coast
                                                     al-defense-front\",\"lastModified\":1776770667798,\"isCustomEditor
                                                     \":false,\"path\":\"D:\\Projects\\AppFox\\coastal-defense-front\",
                                                     \"containingFolderPath\":\"D:\\Projects\\AppFox\",\"version\":\"60
                                                     00.2.6f2\",\"architecture\":\"x86_64\",\"changeset\":\"4a4dcaec654
                                                     1\",\"isFavorite\":false,\"cloudProjectId\":\"729da9d9-41a2-4d9b-9
                                                     e8c-e6037089ec0c\",\"organizationId\":\"unity_ae98db79d463a2785165
                                                     \",\"localProjectId\":\"7cef6c1f27c9bd6429022f33d6a399ce\",\"cloud
                                                     Enabled\":true,\"projectName\":\"Coastal\",\"organizationName\":\"
                                                     appfox-ownership\",\"repositoryName\":\"coastal-defense-front\",\"
                                                     vcsConfigurationPath\":\"D:\\Projects\\AppFox\\coastal-defense-fro
                                                     nt\\.git\\config\",\"vcsProvider\":\"gitlab\",\"hasCustomDisplayNa
                                                     me\":false,\"renderPipeline\":\"Unknown\"},{\"title\":\"alone-in-t
                                                     he-war\",\"lastModified\":1776770423487,\"isCustomEditor\":false,\
                                                     "path\":\"D:\\Projects\\AppFox\\alone-in-the-war\",\"containingFol
                                                     derPath\":\"D:\\Projects\\AppFox\",\"version\":\"6000.0.26f1\",\"a
                                                     rchitecture\":\"x86_64\",\"changeset\":\"ccb7c73d2c02\",\"isFavori
                                                     te\":false,\"localProjectId\":\"5e1af499eecb31145a9f5022396321cd\"
                                                     ,\"cloudEnabled\":true,\"vcsConfigurationPath\":\"D:\\Projects\\Ap
                                                     pFox\\alone-in-the-war\\.git\\config\",\"hasCustomDisplayName\":fa
                                                     lse,\"renderPipeline\":\"Unknown\"},{\"title\":\"umnich2\",\"lastM
                                                     odified\":1776770211414,\"isCustomEditor\":false,\"path\":\"D:\\Pr
                                                     ojects\\AppFox\\umnich2\",\"containingFolderPath\":\"D:\\Projects\
                                                     \AppFox\",\"version\":\"2022.3.62f3\",\"architecture\":\"x86_64\",
                                                     \"changeset\":\"96770f904ca7\",\"isFavorite\":false,\"cloudProject
                                                     Id\":\"03a7b159-853e-4957-ad03-d92251f15d9a\",\"organizationId\":\
                                                     "umnyashka_school\",\"localProjectId\":\"ff398952b24ccdc43a97e92bd
                                                     8e4b248\",\"cloudEnabled\":true,\"projectName\":\"Школа Умняшек\",
                                                     \"vcsConfigurationPath\":\"D:\\Projects\\AppFox\\umnich2\\.git\\co
                                                     nfig\",\"hasCustomDisplayName\":false,\"renderPipeline\":\"BUILT_I
                                                     N\"},{\"title\":\"Bullet Hero Legacy 3\",\"lastModified\":17751286
                                                     20149,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Unity\\Bul
                                                     let Hero Legacy 3\",\"containingFolderPath\":\"D:\\Projects\\Unity
                                                     \",\"version\":\"2021.3.45f2\",\"architecture\":\"x86_64\",\"chang
                                                     eset\":\"88f88f591b2e\",\"isFavorite\":false,\"localProjectId\":\"
                                                     8a5c8b42260cb4f40914cf28acb2fbf4\",\"cloudEnabled\":true,\"organiz
                                                     ationName\":\"vertoker\",\"repositoryName\":\"bullet-hero-legacy\"
                                                     ,\"vcsConfigurationPath\":\"D:\\Projects\\Unity\\Bullet Hero Legac
                                                     y 3\\.git\\config\",\"vcsProvider\":\"github\",\"hasCustomDisplayN
                                                     ame\":false,\"buildTarget\":\"StandaloneWindows64\",\"renderPipeli
                                                     ne\":\"BUILT_IN\"},{\"title\":\"Bullet Hero Legacy\",\"lastModifie
                                                     d\":1775126833792,\"isCustomEditor\":false,\"path\":\"D:\\Projects
                                                     \\Unity\\Bullet Hero Legacy\",\"containingFolderPath\":\"D:\\Proje
                                                     cts\\Unity\",\"version\":\"2019.4.41f2\",\"architecture\":\"x86_64
                                                     \",\"changeset\":\"6b23d448b533\",\"isFavorite\":false,\"cloudProj
                                                     ectId\":\"b5f995a0-866d-46fc-a334-3d5953969d7c\",\"organizationId\
                                                     ":\"limidyfy\",\"localProjectId\":\"5482253bdf3d30e4fb120578125e04
                                                     c2\",\"cloudEnabled\":true,\"projectName\":\"Bullet Hero\",\"organ
                                                     izationName\":\"vertoker\",\"repositoryName\":\"bullet-hero\",\"vc
                                                     sConfigurationPath\":\"D:\\Projects\\Unity\\Bullet Hero Legacy\\.g
                                                     it\\config\",\"vcsProvider\":\"github\",\"hasCustomDisplayName\":f
                                                     alse,\"buildTarget\":\"StandaloneWindows64\",\"renderPipeline\":\"
                                                     URP\"},{\"title\":\"UralGameJam2026\",\"lastModified\":17737735211
                                                     46,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Unity\\UralGa
                                                     meJam2026\",\"containingFolderPath\":\"D:\\Projects\\Unity\",\"ver
                                                     sion\":\"6000.3.9f1\",\"architecture\":\"x86_64\",\"changeset\":\"
                                                     7a9955a4f2fa\",\"isFavorite\":false,\"localProjectId\":\"6dad807fd
                                                     98a9994c9eced3ba8b66e11\",\"cloudEnabled\":true,\"organizationName
                                                     \":\"vertoker\",\"repositoryName\":\"uralgamejam2026\",\"vcsConfig
                                                     urationPath\":\"D:\\Projects\\Unity\\UralGameJam2026\\.git\\config
                                                     \",\"vcsProvider\":\"github\",\"hasCustomDisplayName\":false,\"bui
                                                     ldTarget\":\"StandaloneWindows64\",\"renderPipeline\":\"URP\"},{\"
                                                     title\":\"SRPTestfield\",\"lastModified\":1771683324411,\"isCustom
                                                     Editor\":false,\"path\":\"D:\\Projects\\Unity\\SRPTestfield\",\"co
                                                     ntainingFolderPath\":\"D:\\Projects\\Unity\",\"version\":\"6000.3.
                                                     9f1\",\"architecture\":\"x86_64\",\"changeset\":\"7a9955a4f2fa\",\
                                                     "isFavorite\":false,\"genesisOrgId\":\"10170533344787\",\"cloudPro
                                                     jectId\":\"db98a7c0-d570-47fd-bef5-dd9c4ee96e9b\",\"organizationId
                                                     \":\"vertogpro_unity\",\"localProjectId\":\"780473ba47092b14d82282
                                                     0b918bcb6f\",\"cloudEnabled\":true,\"projectName\":\"SRPTestfield\
                                                     ",\"organizationName\":\"vertoker\",\"repositoryName\":\"srp-testf
                                                     ield\",\"vcsConfigurationPath\":\"D:\\Projects\\Unity\\SRPTestfiel
                                                     d\\.git\\config\",\"vcsProvider\":\"github\",\"hasCustomDisplayNam
                                                     e\":false,\"buildTarget\":\"StandaloneWindows64\",\"renderPipeline
                                                     \":\"SRP\"},{\"title\":\"EcsLite Demo\",\"lastModified\":176876421
                                                     8090,\"isCustomEditor\":false,\"path\":\"D:\\Projects\\Unity\\EcsL
                                                     ite Demo\",\"containingFolderPath\":\"D:\\Projects\\Unity\",\"vers
                                                     ion\":\"6000.2.6f2\",\"architecture\":\"x86_64\",\"changeset\":\"4
                                                     a4dcaec6541\",\"isFavorite\":false,\"cloudProjectId\":\"b99d2c34-6
                                                     7fa-4a5b-be58-2731e60f930e\",\"organizationId\":\"vertogpro_unity\
                                                     ",\"localProjectId\":\"a53256c9455167f4389ee9ac7de28fd9\",\"cloudE
                                                     nabled\":true,\"projectName\":\"EcsLite Demo\",\"vcsConfigurationP
                                                     ath\":\"D:\\Projects\\Unity\\EcsLite Demo\\.git\\config\",\"hasCus
                                                     tomDisplayName\":false,\"buildTarget\":\"StandaloneWindows64\",\"r
                                                     enderPipeline\":\"URP\"}]" --hub-startup-config="{\"hubDisableAnal
                                                     ytics\":false,\"hubDisableAutoUpdate\":false,\"hubDisableCommunity
                                                     \":false,\"hubDisableElevate\":false,\"hubDisableLearn\":false,\"h
                                                     ubDisablePersonalLicense\":false,\"hubDisableSignin\":false,\"hubD
                                                     isableVisualStudioDownload\":false,\"hubDisableWelcomeScreen\":fal
                                                     se,\"analyticsHighlightUI\":false,\"hubDisableSignInRequired\":fal
                                                     se,\"hubEnableWorkOffline\":false,\"connectivityConfig\":{\"CONNEC
                                                     TIVITY_DNS_LOOKUP_HOSTNAME\":\"public-cdn.cloud.unity3d.com\",\"CO
                                                     NNECTIVITY_HTTPS_LOOKUP_HOSTNAME\":\"https://storage.googleapis.co
                                                     m/unitycloud-testtarget/index.html\",\"DNS_TIMEOUT\":500,\"HTTP_HE
                                                     AD_TIMEOUT\":1000,\"OFF_TO_ON_CHECK_INTERVAL\":30000,\"ON_TO_OFF_C
                                                     HECK_INTERVAL\":600000},\"betaFeedbackUrl\":\"https://docs.google.
                                                     com/forms/d/e/1FAIpQLSc2qwlO0Boye0TTPRMvJ0w_L_gOBJu7Xi-rEwSwv25ooT
                                                     17QQ/viewform\",\"newUserOnboarding\":{}}" --hub-startup-prefs="{\
                                                     "sortPreferences\":{\"sortBy\":\"lastModified\",\"sortDirection\":
                                                     \"ascending\"},\"tablePreferences\":{\"isFavorite\":true,\"isVersi
                                                     onControlConnected\":true,\"cloudServices\":true,\"lastModified\":
                                                     true,\"version\":true,\"tags\":false,\"buildTarget\":true,\"curren
                                                     tBranch\":false,\"hideMissingProjects\":false,\"sizeInBytes\":true
                                                     }}" --hub-startup-signed-in=true --hub-startup-getsetup="{\"hasSee
                                                     nGetSetUp\":true,\"shouldHideGetSetUp\":true,\"hubLicenseEulaAccep
                                                     tedAt\":\"2026-06-22T00:00:00Z\"}" --hub-startup-wco-overlay=true
                                                     --hub-startup-language=en /prefetch:1
    52148           24664 Unity.exe                  "C:\Unity\Editor\6000.6.0f1\Editor\Unity.exe" "-adb2" "-batchMode"
                                                      "-noUpm" "-name" "AssetImportWorkerHW1" "-projectPath" "C:/Projec
                                                     ts/Unity/Bullet Hero" "-logFile" "Logs/AssetImportWorkerHW1.log" "
                                                     -srvPort" "56471" "-parentPid" "24664" "-analyticsCloudUserId" "10
                                                     170533344784" "-analyticsLocalProjectId" "f51e0754aa68def4f847423d
                                                     4e936a09" "-editorAnalyticsEnabled" "0" "-cbmEditorLicense" "3deb8
                                                     ed309f3cac605f96c99f3b6d1b9a0cd13dc" "-cbmMachineId" "QoE1GSDDZMDS
                                                     dEN8O172q8sObUg=" "-licensingIpc" "LicenseClient-vertoker" "-noDia
                                                     gnosticSwitchPersistentStore" "-job-worker-count" "7" "-background
                                                     -job-worker-count" "8" "-asset-garbage-collectors" "1" "-force-d3d
                                                     12" "-name" "AssetImport"
    29120           24664 UnityAutoQuitter.exe       "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityAutoQuitter.exe
                                                     " "24664" "52148"
    47820           52148 UnityCrashHandler64.exe    "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityCrashHandler64.
                                                     exe" --attach 52148 2327956557824
    51212           52148 UnityShaderCompiler.exe    "C:\Unity\Editor\6000.6.0f1\Editor\Data\Tools\UnityShaderCompiler.
                                                     exe" "C:/Unity/Editor/6000.6.0f1/Editor/Data" "./Logs/shadercompil
                                                     er-AssetImportWorkerHW1-0.log" "0" "-local-ipc-stream=ShaderCompil
                                                     erIPC-52148-9444" "C:/Unity/Editor/6000.6.0f1/Editor/Data/Playback
                                                     Engines"
    30956           10124 steam.exe                  "C:\Program Files (x86)\Steam\steam.exe"
    23920           30956 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " -nocrashdialog "-lang=ru_RU" "-cachedir=C:\Users\vertoker\AppDat
                                                     a\Local\Steam\htmlcache" "-steampid=30956" "-buildid=1788652215" "
                                                     -steamid=0" "-logdir=C:\Program Files (x86)\Steam\logs" "-uimode=7
                                                     " "-startcount=0" "-steamuniverse=Public" "-realm=Global" "-client
                                                     ui=C:\Program Files (x86)\Steam\clientui" "-steampath=C:\Program F
                                                     iles (x86)\Steam\steam.exe" "-launcher=0" "--valve-initial-threadp
                                                     ool-size=4" --valve-enable-site-isolation --enable-smooth-scrollin
                                                     g "--log-file=C:\Program Files (x86)\Steam\logs\cef_log.txt" --dis
                                                     able-quick-menu --disable-component-update "--gaia-url=http://disa
                                                     bled.invalid" "--enable-features=PlatformHEVCDecoderSupport" "--di
                                                     sable-features=WinRetrieveSuggestionsOnlyOnDemand,SpareRendererFor
                                                     SitePerProcess,DcheckIsFatal,BlockPromptsIfIgnoredOften,WebUsbDevi
                                                     ceDetection,ValveFFmpegAllowLowDelayHEVC"
    38172            1472 steamservice.exe
    28336           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=crashpad-handler /prefetch:4 --max-uploads=5 --max-db-siz
                                                     e=20 --max-db-age=5 --monitor-self-annotation=ptype=crashpad-handl
                                                     er "--database=C:\Program Files (x86)\Steam\dumps" "--metrics-dir=
                                                     C:\Users\vertoker\AppData\Local\CEF\User Data" --url=https://crash
                                                     .steampowered.com/submit --annotation=platform=win64 --annotation=
                                                     product=cefwebhelper --annotation=version=1788652215 --initial-cli
                                                     ent-data=0x300,0x304,0x308,0x2fc,0x30c,0x7ffe977eaea0,0x7ffe977eae
                                                     ac,0x7ffe977eaeb8
    19080           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=gpu-process --start-stack-profiler --enable-chrome-runtim
                                                     e --user-data-dir="C:\Users\vertoker\AppData\Local\Steam\htmlcache
                                                     " --user-agent-product="Valve Steam Client" --buildid=1788652215 -
                                                     -steamid=0 --valve-initial-threadpool-size=4 --gpu-preferences=WAA
                                                     AAAAAAADgAAAMAAAAAAAAAAAAAAAAAABgAAEAAAA4AAAAAAAAAAAAAAAEAAAAAAAAA
                                                     AAAAAAAAAAAAAAAAAAAAAAAAAAAGAAAAAAAAAAYAAAAAAAAAAgAAAAAAAAACAAAAAA
                                                     AAAAIAAAAAAAAAA== --field-trial-handle=1844,i,12988080531512471328
                                                     ,14633856882405312699,262144 --enable-features=PlatformHEVCDecoder
                                                     Support --disable-features=BlockPromptsIfIgnoredOften,DcheckIsFata
                                                     l,SpareRendererForSitePerProcess,ValveFFmpegAllowLowDelayHEVC,WebU
                                                     sbDeviceDetection,WinRetrieveSuggestionsOnlyOnDemand --variations-
                                                     seed-version --enable-logging=handle --log-file=1820 --mojo-platfo
                                                     rm-channel-handle=1840 /prefetch:2
    47636           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=utility --utility-sub-type=network.mojom.NetworkService -
                                                     -lang=ru --service-sandbox-type=none --start-stack-profiler --enab
                                                     le-chrome-runtime --user-data-dir="C:\Users\vertoker\AppData\Local
                                                     \Steam\htmlcache" --user-agent-product="Valve Steam Client" --buil
                                                     did=1788652215 --steamid=0 --valve-initial-threadpool-size=4 --fie
                                                     ld-trial-handle=2200,i,12988080531512471328,14633856882405312699,2
                                                     62144 --enable-features=PlatformHEVCDecoderSupport --disable-featu
                                                     res=BlockPromptsIfIgnoredOften,DcheckIsFatal,SpareRendererForSiteP
                                                     erProcess,ValveFFmpegAllowLowDelayHEVC,WebUsbDeviceDetection,WinRe
                                                     trieveSuggestionsOnlyOnDemand --variations-seed-version --enable-l
                                                     ogging=handle --log-file=2208 --mojo-platform-channel-handle=2204
                                                     /prefetch:11
    13740           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=utility --utility-sub-type=storage.mojom.StorageService -
                                                     -lang=ru --service-sandbox-type=service --enable-chrome-runtime --
                                                     user-data-dir="C:\Users\vertoker\AppData\Local\Steam\htmlcache" --
                                                     user-agent-product="Valve Steam Client" --buildid=1788652215 --ste
                                                     amid=0 --valve-initial-threadpool-size=4 --field-trial-handle=2280
                                                     ,i,12988080531512471328,14633856882405312699,262144 --enable-featu
                                                     res=PlatformHEVCDecoderSupport --disable-features=BlockPromptsIfIg
                                                     noredOften,DcheckIsFatal,SpareRendererForSitePerProcess,ValveFFmpe
                                                     gAllowLowDelayHEVC,WebUsbDeviceDetection,WinRetrieveSuggestionsOnl
                                                     yOnDemand --variations-seed-version --enable-logging=handle --log-
                                                     file=2316 --mojo-platform-channel-handle=2304 /prefetch:13
     6480           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=renderer --enable-chrome-runtime --user-data-dir="C:\User
                                                     s\vertoker\AppData\Local\Steam\htmlcache" --user-agent-product="Va
                                                     lve Steam Client" --buildid=1788652215 --steamid=0 --valve-initial
                                                     -threadpool-size=4 --gaia-url=http://disabled.invalid --lang=ru --
                                                     device-scale-factor=1 --num-raster-threads=4 --enable-main-frame-b
                                                     efore-activation --renderer-client-id=6 --time-ticks-at-unix-epoch
                                                     =-1788851378517090 --launch-time-ticks=113349328389 --field-trial-
                                                     handle=4180,i,12988080531512471328,14633856882405312699,262144 --e
                                                     nable-features=PlatformHEVCDecoderSupport --disable-features=Block
                                                     PromptsIfIgnoredOften,DcheckIsFatal,SpareRendererForSitePerProcess
                                                     ,ValveFFmpegAllowLowDelayHEVC,WebUsbDeviceDetection,WinRetrieveSug
                                                     gestionsOnlyOnDemand --variations-seed-version --enable-logging=ha
                                                     ndle --log-file=4192 --mojo-platform-channel-handle=4188 /prefetch
                                                     :1
    36276           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=renderer --enable-chrome-runtime --user-data-dir="C:\User
                                                     s\vertoker\AppData\Local\Steam\htmlcache" --user-agent-product="Va
                                                     lve Steam Client" --buildid=1788652215 --steamid=0 --valve-initial
                                                     -threadpool-size=4 --gaia-url=http://disabled.invalid --lang=ru --
                                                     device-scale-factor=1 --num-raster-threads=4 --enable-main-frame-b
                                                     efore-activation --renderer-client-id=9 --time-ticks-at-unix-epoch
                                                     =-1788851378517090 --launch-time-ticks=113356709630 --field-trial-
                                                     handle=5884,i,12988080531512471328,14633856882405312699,262144 --e
                                                     nable-features=PlatformHEVCDecoderSupport --disable-features=Block
                                                     PromptsIfIgnoredOften,DcheckIsFatal,SpareRendererForSitePerProcess
                                                     ,ValveFFmpegAllowLowDelayHEVC,WebUsbDeviceDetection,WinRetrieveSug
                                                     gestionsOnlyOnDemand --variations-seed-version --enable-logging=ha
                                                     ndle --log-file=5784 --mojo-platform-channel-handle=4560 /prefetch
                                                     :1
    51024           23920 steamwebhelper.exe         "C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe
                                                     " --type=renderer --start-stack-profiler --enable-chrome-runtime -
                                                     -user-data-dir="C:\Users\vertoker\AppData\Local\Steam\htmlcache" -
                                                     -user-agent-product="Valve Steam Client" --buildid=1788652215 --st
                                                     eamid=0 --valve-initial-threadpool-size=4 --gaia-url=http://disabl
                                                     ed.invalid --lang=ru --device-scale-factor=1 --num-raster-threads=
                                                     4 --enable-main-frame-before-activation --renderer-client-id=13 --
                                                     time-ticks-at-unix-epoch=-1788851378517090 --launch-time-ticks=113
                                                     385948846 --field-trial-handle=5640,i,12988080531512471328,1463385
                                                     6882405312699,262144 --enable-features=PlatformHEVCDecoderSupport
                                                     --disable-features=BlockPromptsIfIgnoredOften,DcheckIsFatal,SpareR
                                                     endererForSitePerProcess,ValveFFmpegAllowLowDelayHEVC,WebUsbDevice
                                                     Detection,WinRetrieveSuggestionsOnlyOnDemand --variations-seed-ver
                                                     sion --enable-logging=handle --log-file=5908 --mojo-platform-chann
                                                     el-handle=5312 /prefetch:1


PS C:\Users\vertoker\source\repos>
