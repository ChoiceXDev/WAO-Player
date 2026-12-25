# ChoiceX - We aRe oNe - Player

Webradio-Player für TechnoBase.FM, HouseTime.FM, HardBase.FM und TranceBase.FM mit Senderwahl, Titelanzeige, Sendeplan, WAO-Login und Grüßen & Wünschen.

## Installation

1. Auf der Seite [Releases](https://github.com/ChoiceXDev/WAO-Player/releases/latest) die Datei `ChoiceX-We-aRe-oNe-Player-Setup-<Version>.exe` herunterladen.
2. Setup starten und den Anweisungen folgen. .NET ist bereits enthalten, es muss nichts zusätzlich installiert werden.
3. Falls Windows „Der Computer wurde durch Windows geschützt“ meldet: auf **Weitere Informationen** und dann **Trotzdem ausführen** klicken.

Der Player installiert sich für den angemeldeten Benutzer und braucht keine Administratorrechte.

## Updates

Beim Start prüft der Player, ob auf GitHub eine neuere Version liegt. Ist das der Fall, erscheint im Player der Hinweis **Update verfügbar**. Nach einem Klick lädt der Player das neue Setup, installiert es und startet neu. Einstellungen und gespeicherte Logins bleiben erhalten.

## Für Entwickler

Voraussetzungen: .NET 8 SDK, Inno Setup 6, GitHub CLI (`gh`).

```powershell
# Player bauen und Installer erzeugen -> dist\ChoiceX-We-aRe-oNe-Player-Setup-<Version>.exe
.\build-release.ps1

# Zusätzlich Tag setzen und Release auf GitHub veröffentlichen
.\build-release.ps1 -Publish
```

Die Versionsnummer steht in `WaoPlayer\WaoPlayer.csproj`. Neue Einträge kommen in `WaoPlayer\Changelog.cs`. Das GitHub-Repo für die Update-Prüfung steht in `WaoPlayer\update-config.json`.

## macOS

Die Mac-Version liegt als Electron-App unter `mac\`. Die DMG-Dateien werden auf einem macOS-Runner gebaut. Ohne Apple-Zertifikat ist die App unsigniert: DMG öffnen, die App in den Programme-Ordner ziehen, beim ersten Start Rechtsklick und **Öffnen** wählen.
