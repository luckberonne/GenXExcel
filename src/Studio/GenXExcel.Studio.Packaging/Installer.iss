; Empaqueta una app generada por GenXExcel (publish self-contained) en un instalador
; con Inno Setup. Pensado para invocarse desde el Studio (o a mano durante desarrollo)
; sobre la carpeta de "dotnet publish" de un proyecto ya generado y compilado.
;
; Uso:
;   ISCC.exe Installer.iss /DAppName="MiApp" /DPublishDir="C:\ruta\publish" /DOutputDir="C:\ruta\salida"
;
; PublishDir debe ser el resultado de:
;   dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=false
; para que el instalador no dependa de que la máquina destino tenga .NET instalado.

#ifndef AppName
  #define AppName "GeneratedApp"
#endif
#ifndef PublishDir
  #define PublishDir "..\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\installer-output"
#endif
#ifndef AppExeName
  #define AppExeName AppName + ".exe"
#endif

[Setup]
AppName={#AppName}
AppVersion=1.0.0
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Ejecutar {#AppName}"; Flags: nowait postinstall skipifsilent
