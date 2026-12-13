# Records raw guard voice lines with the built-in Windows TTS voice (Microsoft David).
# Then process them:  dotnet run sfxgen.cs -- <outDir> voices <ttsDir>
# Each situation has 4 variants (VO_Guard_<Situation>_01..04); guards pick one at random.
param([string]$OutDir = "$PSScriptRoot\tts_raw")
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $OutDir | Out-Null
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(44100, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$voice = "Microsoft David Desktop"

$lines = [ordered]@{
    "Spotted" = @("Hey! Come over here!", "There he is!", "Intruder! Over there!", "I see you!")
    "InRange" = @("You are going to die!", "Take him down!", "Open fire!", "You're dead!")
    "Chase"   = @("I will catch you!", "You can't run forever!", "Stop right there!", "Don't let him escape!")
    "Search"  = @("Where is he hiding?", "Where did he go?", "I know you're here somewhere.", "Check the corners!")
}
$rates = @(1, 2, 1, 0)

foreach ($k in $lines.Keys) {
    for ($i = 0; $i -lt 4; $i++) {
        $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
        $s.SelectVoice($voice); $s.Rate = $rates[$i]; $s.Volume = 100
        $s.SetOutputToWaveFile(("{0}\VO_Guard_{1}_{2:D2}.wav" -f $OutDir, $k, ($i + 1)), $fmt)
        $s.Speak($lines[$k][$i]); $s.Dispose()
    }
}

# Death cries are not TTS: they are synthesized in sfxgen.cs (VO_Guard_Death_01..03).
