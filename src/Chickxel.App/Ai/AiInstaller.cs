using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// 사용자가 승인한 뒤 보이는 터미널에서 공식 설치 명령을 실행한다. 설치(<c>login</c>)는 로그인까지 이어 주고, 업데이트는 로그인을 건너뛴다(로그인은 CLI가 그대로 기억함).
/// </summary>
internal static partial class AiInstaller
{
    /// <summary>터미널에서 실행할 일(확인 창에 보임). <paramref name="login"/>이 아니면 마지막 "설치 성공 후: … login" 줄을 뺀다.</summary>
    internal static string Preview(AiProvider provider, bool login = true)
    {
        if (provider == AiProvider.Antigravity && provider.LocateAutomatically() is not null)
            return login ? AntigravityUpdate + "\n" + AfterInstall(provider) : AntigravityUpdate;
        var text = HasOwnInstaller(provider)
            ? OperatingSystem.IsWindows() ? ForProvider(provider, UiStrings.S_AiInstaller_Preview_A6B5B3079B) : ForProvider(provider, UiStrings.S_AiInstaller_Preview_91DCED206B)
            : ForProvider(provider, OperatingSystem.IsWindows() ? UiStrings.S_AiInstaller_Preview_AD9D1D8075 : UiStrings.S_AiInstaller_Preview_425F99142F);
        return login ? text : text[..Math.Max(0, text.TrimEnd().LastIndexOf('\n'))].TrimEnd();
    }

    /// <summary>설치·업데이트 터미널을 연다. <paramref name="login"/>이면 설치 뒤 로그인까지, 아니면 업데이트만 하고 끝낸다.</summary>
    internal static bool OpenTerminal(AiProvider provider, out string error, bool login = true)
    {
        error = "";
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            error = UiStrings.S_AiInstaller_OpenTerminal_A5D29502C5;
            return false;
        }
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "chickxel-ai");
            Directory.CreateDirectory(dir);
            // 한 번 연 설치 창의 스크립트를 다음 설치 시 덮어쓰지 않는다.
            var script = Path.Combine(dir, $"install-{provider.Id}-{Guid.NewGuid():N}" + (OperatingSystem.IsWindows() ? ".cmd" : ".command"));
            if (OperatingSystem.IsWindows() && !HasOwnInstaller(provider))
                File.WriteAllText(script + ".ps1", WindowsNodeScript
                    .Replace("__NODE_FOLDER_EXISTS__", PowerShellLiteral(UiStrings.AiInstaller_NodeFolderExists).Replace("{path}", "' + $target + '"))
                    .Replace("__NODE_LTS_MISSING__", PowerShellLiteral(UiStrings.AiInstaller_NodeLtsMissing))
                    .Replace("__NODE_HASH_FAILED__", PowerShellLiteral(UiStrings.AiInstaller_NodeHashFailed)), new UTF8Encoding(false));
            File.WriteAllText(script, OperatingSystem.IsWindows() ? WindowsScript(provider, login).Replace("\n", "\r\n") : MacScript(provider, login), new UTF8Encoding(false));
            if (OperatingSystem.IsMacOS())
            {
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                using var p = Process.Start(new ProcessStartInfo("open")
                {
                    ArgumentList = { "-a", "Terminal", script },
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (p is not null && p.WaitForExit(5000) && p.ExitCode == 0) return true;
                error = UiStrings.S_AiInstaller_OpenTerminal_91B288994C;
                return false;
            }
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe")
            {
                ArgumentList = { "/k", script },
                UseShellExecute = true,
            }))
                if (p is not null) return true;
            error = UiStrings.S_AiInstaller_OpenTerminal_85390FEF5C;
            return false;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string PowerShellLiteral(string text) => "'" + text.Replace("'", "''") + "'";

    /// <summary>이미 깔린 Antigravity CLI의 업데이트 명령(공식 설치 스크립트는 이미 있으면 아무 일도 하지 않음).</summary>
    private const string AntigravityUpdate = "agy update";

    /// <summary>npm이 아니라 공식 설치 스크립트로 까는 CLI인지.</summary>
    private static bool HasOwnInstaller(AiProvider provider) => provider.Id is "claude" or "antigravity";

    /// <summary>설치 안내의 마지막 줄("설치 성공 후: … login").</summary>
    private static string AfterInstall(AiProvider provider)
        => ForProvider(provider, UiStrings.S_AiInstaller_Preview_91DCED206B).TrimEnd() is var text ? text[(text.LastIndexOf('\n') + 1)..] : "";

    /// <summary>
    /// 설치 글을 그 CLI에 맞춘다: Claude Code·Codex 글은 그대로, Gemini CLI는 Codex 글에서 패키지·명령 이름만 바꾸고 로그인 명령 대신 대화형 <c>gemini</c>를 띄운다
    /// (Gemini CLI는 처음 띄울 때 인증 방식을 묻는다). Antigravity CLI는 Claude Code 글에서 설치 주소·폴더·명령을 바꾸고, 이미 로그인돼 있으면 로그인을 건너뛴다.
    /// </summary>
    private static string ForProvider(AiProvider provider, string text) => provider.Id switch
    {
        "gemini" => text.Replace("@openai/codex", "@google/gemini-cli").Replace("codex login", "gemini")
            .Replace("where codex", "where gemini").Replace("command -v codex", "command -v gemini"),
        "antigravity" => text.Replace("https://claude.ai/install.", "https://antigravity.google/cli/install.")
            .Replace(@"%USERPROFILE%\.local\bin", @"%LOCALAPPDATA%\agy\bin")
            .Replace("call claude auth login", "call agy login --status >nul 2>nul || call agy login").Replace("claude auth login", "agy login")
            .Replace("where claude", "where agy").Replace("command -v claude", "command -v agy"),
        _ => text,
    };

    private static string ShellQuote(string text) => "'" + text.Replace("'", "'\\''") + "'";

    private static string BatchMessage(string text)
    {
        var command = "Write-Output " + PowerShellLiteral(text);
        return "powershell -NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
    }

    // 배치 명령은 번역하면 실행이 깨지므로 중립 리소스에서 읽고, 사용자 안내만 안전한 명령으로 바꾼다.
    // PSModulePath는 비운다: PowerShell 7(pwsh)에서 띄운 Chickxel이면 그 모듈 경로가 물려 와 Windows PowerShell 5.1이 Get-FileHash 같은
    // 기본 명령을 못 찾고(Claude 설치 스크립트·Node 확인이 실패) — 비우면 5.1이 제 기본 경로를 쓴다.
    // 내려받는 동안 창이 비어 보이지 않게 먼저 시작 안내를 보이고, 업데이트(login 아님)는 로그인 줄을 빼고 업데이트 안내로 끝낸다.
    // 리소스 글의 줄 끝은 체크아웃에 따라 CRLF일 수 있어 LF로 맞춘 뒤 고친다(CRLF면 시작 줄을 못 찾아 PSModulePath를 비우지 못했음) — 파일에 쓸 때 CRLF로.
    private static string WindowsScript(AiProvider provider, bool login)
    {
        var script = ForProvider(provider, UiStrings.ResourceManager.GetString(
            HasOwnInstaller(provider) ? "S_AiInstaller_WindowsScript_CF3206EDC2" : "S_AiInstaller_WindowsScript_60DF0BBF87",
            System.Globalization.CultureInfo.InvariantCulture)!.ReplaceLineEndings("\n"));
        if (provider == AiProvider.Antigravity && provider.LocateAutomatically() is { } installed)
            script = InstallLine().Replace(script, _ => $"call \"{installed}\" update\n");
        if (!login) script = LoginLines().Replace(script, "");
        var start = "chcp 65001 >nul\n";
        script = script.Replace(start, start + "set \"PSModulePath=\"\n" + BatchMessage(UiStrings.FormatAiInstaller_Starting(product: provider.ProductName)) + "\n");
        return script.Replace("echo __LOGIN_COMPLETE__", BatchMessage(login ? UiStrings.AiInstaller_LoginComplete : UiStrings.AiInstaller_UpdateComplete))
            .Replace("echo __LOGIN_FAILED__", BatchMessage(login ? UiStrings.AiInstaller_LoginFailed : UiStrings.AiInstaller_UpdateFailed));
    }

    /// <summary>Windows 설치 스크립트의 로그인 두 줄(로그인 명령과 실패 검사).</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^call (?:claude auth login|codex login|gemini|agy login --status [^\r\n]*)\r?\nif errorlevel 1 goto failed\r?\n", System.Text.RegularExpressions.RegexOptions.Multiline)]
    private static partial System.Text.RegularExpressions.Regex LoginLines();

    /// <summary>공식 설치 스크립트를 돌리는 줄.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^powershell -NoProfile -Command ""irm [^\r\n]*\r?\n", System.Text.RegularExpressions.RegexOptions.Multiline)]
    private static partial System.Text.RegularExpressions.Regex InstallLine();

    /// <summary>winget이 없는 Windows에서도 관리자 권한 없이 공식 Node.js LTS와 npm을 설치한다.</summary>
    private const string WindowsNodeScript = """
        $ErrorActionPreference = 'Stop'
        $target = Join-Path $env:LOCALAPPDATA 'Chickxel\Node'
        if (Test-Path (Join-Path $target 'node.exe')) { exit 0 }
        if (Test-Path $target) { throw __NODE_FOLDER_EXISTS__ }
        $temp = Join-Path $env:TEMP ('chickxel-node-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $temp | Out-Null
        try {
            $release = Invoke-RestMethod 'https://nodejs.org/dist/index.json' | Where-Object { $_.lts -ne $false } | Select-Object -First 1
            if (!$release) { throw __NODE_LTS_MISSING__ }
            $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
            $name = "node-$($release.version)-win-$arch.zip"
            $url = "https://nodejs.org/dist/$($release.version)"
            $zip = Join-Path $temp $name
            Invoke-WebRequest "$url/$name" -OutFile $zip
            $sums = (Invoke-WebRequest "$url/SHASUMS256.txt").Content
            $match = [regex]::Match($sums, '(?m)^([0-9a-fA-F]{64})  ' + [regex]::Escape($name) + '\r?$')
            if (!$match.Success -or (Get-FileHash -Algorithm SHA256 $zip).Hash -ne $match.Groups[1].Value) {
                throw __NODE_HASH_FAILED__
            }
            $unpack = Join-Path $temp 'unpack'
            Expand-Archive -LiteralPath $zip -DestinationPath $unpack
            New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
            Move-Item -LiteralPath (Join-Path $unpack "node-$($release.version)-win-$arch") -Destination $target
        } finally {
            Remove-Item -LiteralPath $temp -Recurse -Force
        }
        """;

    private static string MacScript(AiProvider provider, bool login)
    {
        var setup = provider.Id == "claude"
            ? """
              curl -fsSL https://claude.ai/install.sh | bash || fail
              command -v claude >/dev/null 2>&1 || fail
              claude auth login || fail
              """
            : provider.Id == "antigravity"
            ? $$"""
              if command -v agy >/dev/null 2>&1; then
                {{AntigravityUpdate}} || fail
              else
                {{AntigravityConfig.UnixInstall}} || fail
              fi
              command -v agy >/dev/null 2>&1 || fail
              agy login --status >/dev/null 2>&1 || agy login || fail
              """
            : ForProvider(provider, """
              if ! command -v npm >/dev/null 2>&1; then
                if command -v brew >/dev/null 2>&1; then
                  brew install node || fail
                else
                  export NVM_DIR="$HOME/.nvm"
                  curl -fsSL https://raw.githubusercontent.com/nvm-sh/nvm/v0.40.3/install.sh -o "$TMPDIR/chickxel-nvm-install.sh" || fail
                  PROFILE=/dev/null bash "$TMPDIR/chickxel-nvm-install.sh" || fail
                  . "$NVM_DIR/nvm.sh" || fail
                  nvm install --lts || fail
                fi
              fi
              command -v npm >/dev/null 2>&1 || fail
              npm install -g --prefix "$HOME/.npm-global" @openai/codex || fail
              export PATH="$HOME/.npm-global/bin:$PATH"
              command -v codex >/dev/null 2>&1 || fail
              codex login || fail
              """);
        // 업데이트는 로그인 줄을 빼고 업데이트 안내로 끝낸다. 원문 줄 끝은 체크아웃에 따라 CRLF일 수 있어 LF로 맞춘다(bash는 CR을 명령의 일부로 읽음).
        if (!login) setup = string.Join('\n', setup.ReplaceLineEndings("\n").Split('\n').Where(l => l.TrimStart() is var t
            && !t.StartsWith("claude auth login", StringComparison.Ordinal) && !t.StartsWith("codex login", StringComparison.Ordinal) && !t.StartsWith("gemini ||", StringComparison.Ordinal)
            && !t.StartsWith("agy login", StringComparison.Ordinal)));
        return ("#!/bin/bash\nexport PATH=\"$HOME/.local/bin:$HOME/.npm-global/bin:/opt/homebrew/bin:/usr/local/bin:$PATH\"\n" +
                "fail() { printf '%s\\n' " + ShellQuote(login ? UiStrings.AiInstaller_LoginFailed : UiStrings.AiInstaller_UpdateFailed) + "; exit 1; }\n" +
                "printf '%s\\n' " + ShellQuote(UiStrings.FormatAiInstaller_Starting(product: provider.ProductName)) + "\n" +
                setup + "\nprintf '%s\\n' " + ShellQuote(login ? UiStrings.AiInstaller_LoginComplete : UiStrings.AiInstaller_UpdateComplete) + "\n").ReplaceLineEndings("\n");
    }
}
