@echo off
rem Build OH2Launcher.exe with the .NET Framework compiler that ships with Windows.
rem C# 5 only - the bundled csc does not understand newer syntax.

setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found. .NET Framework 4.x is required.
    exit /b 1
)

set SRC=%~dp0src
set OUT=%~dp0OH2Launcher.exe

"%CSC%" /nologo /target:winexe /optimize+ /unsafe ^
  /out:"%OUT%" ^
  /win32icon:"%SRC%\app.ico" ^
  /r:System.dll ^
  /r:System.Core.dll ^
  /r:System.Drawing.dll ^
  /r:System.Windows.Forms.dll ^
  /r:System.IO.Compression.dll ^
  /r:System.IO.Compression.FileSystem.dll ^
  "%SRC%\Program.cs" ^
  "%SRC%\MainForm.cs" ^
  "%SRC%\MainForm.Pages.cs" ^
  "%SRC%\MainForm.Performance.cs" ^
  "%SRC%\MainForm.Stability.cs" ^
  "%SRC%\MainForm.Wish.cs" ^
  "%SRC%\AutoScale.cs" ^
  "%SRC%\GradientButton.cs" ^
  "%SRC%\MainForm.Save.cs" ^
  "%SRC%\DefaultSettings.cs" ^
  "%SRC%\MainForm.Defaults.cs" ^
  "%SRC%\MainForm.Backups.cs" ^
  "%SRC%\MainForm.ModRepo.cs" ^
  "%SRC%\MainForm.ModMeta.cs" ^
  "%SRC%\MainForm.TankBook.cs" ^
  "%SRC%\MainForm.ImageRes.cs" ^
  "%SRC%\MainForm.Model3D.cs" ^
  "%SRC%\MainForm.Blacklist.cs" ^
  "%SRC%\MainForm.VoicePreview.cs" ^
  "%SRC%\MainForm.Oh2Status.cs" ^
  "%SRC%\MainForm.Thanks.cs" ^

  "%SRC%\MainForm.Fixes.cs" ^
  "%SRC%\MainForm.Oh2Options.cs" ^
  "%SRC%\MainForm.TankImport.cs" ^
  "%SRC%\MainForm.Model3D.Dds.cs" ^
  "%SRC%\MainForm.VoicePage.cs" ^
  "%SRC%\MainForm.SoundBank.cs" ^
  "%SRC%\MainForm.Dirty.cs" ^
    "%SRC%\MainForm.OfflineReward.cs" ^
  "%SRC%\MainForm.Health.cs" ^
  "%SRC%\MainForm.Lottery.cs" ^
  "%SRC%\MainForm.ChatLines.cs" ^
  "%SRC%\MainForm.Toast.cs" ^
  "%SRC%\MainForm.MapBlacklist.cs" ^
  "%SRC%\MainForm.PerfectSave.cs" ^
  "%SRC%\MainForm.Diagnostics.cs" ^
  "%SRC%\MainForm.ConflictDetails.cs" ^
  "%SRC%\MainForm.Store.cs" ^
  "%SRC%\MainForm.ModRepo.Desc.cs" ^
  "%SRC%\MainForm.PlayerData.cs" ^
  "%SRC%\MainForm.PlayerData.Edit.cs" ^
  "%SRC%\MainForm.Lootbox.cs" ^
  "%SRC%\MainForm.DeployAll.cs" ^
  "%SRC%\MainForm.History.cs" ^
  "%SRC%\MainForm.Records.cs" ^
  "%SRC%\MainForm.HistoryExtra.cs" ^
  "%SRC%\MainForm.VehicleRules.cs" ^
  "%SRC%\MainForm.CheatPage.cs" ^
  "%SRC%\MainForm.Jokes.cs" ^
  "%SRC%\MainForm.Language.cs" ^
  "%SRC%\MainForm.TeamPreset.cs" ^
  "%SRC%\MainForm.Crew.cs" ^
  "%SRC%\MainForm.Log.cs" ^
  "%SRC%\MainForm.Slots.cs" ^
  "%SRC%\MainForm.Crash.cs" ^
  "%SRC%\MainForm.NextBattle.cs" ^
  "%SRC%\MainForm.Progress.cs" ^
  "%SRC%\MainForm.UserDefaults.cs" ^
  "%SRC%\MainForm.Scheme.cs" ^
  "%SRC%\MainForm.About.cs" ^
  "%SRC%\MainForm.DeployInline.cs" ^
  "%SRC%\Json.cs" ^
  "%SRC%\ConfigFile.cs" ^
  "%SRC%\GameLocator.cs" ^
  "%SRC%\Deployer.cs" ^
  "%SRC%\Lang.cs"

if errorlevel 1 (
    echo [ERROR] build failed.
    exit /b 1
)
echo [OK] built: %OUT%
endlocal
