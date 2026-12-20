namespace WaoPlayer;

internal static class Changelog
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new("1.5.0",
        [
            "Installer für die Weitergabe, .NET ist enthalten",
            "Automatische Updates über GitHub",
            "Grüße und Wünsche werden wieder angenommen"
        ]),
        new("1.4.2",
        [
            "Grüße und Wünsche senden Artist, Tracktitel und Nachricht wie auf der Senderseite"
        ]),
        new("1.4.1",
        [
            "Begrüßung und Wunschbox lesen Nickname, Vorname und Nachname aus Mein Profil"
        ]),
        new("1.4.0",
        [
            "Begrüßung und Wunschbox zeigen den Profil-Nickname",
            "Grüße & Wünsche zeigt das &-Zeichen im Button",
            "Stage öffnet die Senderwahl und lässt den Stream weiterlaufen",
            "Mute-Taste, moderner Lautstärkeregler und gespeicherte Lautstärke",
            "Lautsprecherwahl im dunklen Player-Design",
            "Die letzten fünf Tracks stehen ohne Scrollen untereinander",
            "Nächste Show zeigt Uhrzeit und DJ-Name auf einer Linie",
            "Changelog ist größer, ohne Auto-Markierung und mit Trennlinien"
        ]),
        new("1.3.0",
        [
            "Wunschbox zeigt den Profil-Nickname statt eines DJ-Feldes",
            "Track steht vor Interpret, beide mit Autocomplete und optional",
            "Senden und Abbrechen sitzen unter der Nachricht",
            "Nach dem Login erscheint ein Gruß mit Nickname passend zur Tageszeit",
            "Favoritensender startet direkt beim Öffnen",
            "Twitch-Hinweis erscheint nur, wenn der Senderkanal live ist",
            "Optionaler leichter Schneefall, standardmäßig aus",
            "Next-Show-Zeit und DJ-Name stehen wieder in einer Linie",
            "Programm-Icon ist wieder sichtbar",
            "Changelog im Credits-Fenster"
        ]),
        new("1.2.0",
        [
            "WAO-Player.exe liegt im Hauptverzeichnis",
            "Nächste Show zeigt Von-Bis und das DJ-Bild",
            "DJ-Bild, Track-Cover und Next-DJ-Bild haben abgerundete Ecken",
            "WAO-Login und Grüße & Wünsche für den aktuellen Sender",
            "Doppelklick auf die Version öffnet Credits mit ChoiceX-Kontakten"
        ]),
        new("1.1.0",
        [
            "Startdatei Start-WAO-Player.bat",
            "Überarbeitetes Next-Show-Layout",
            "Fallback-Cover mit We-aRe-oNe-Logo",
            "DJ-Profil öffnet sich nach Klick auf den DJ-Namen",
            "Versionszeile und vorbereitete Update-Prüfung"
        ]),
        new("1.0.0",
        [
            "Erste Version mit Senderwahl, Stream, DJ, Track, Playlist, Lautstärke und Ausgabegerät"
        ])
    ];
}

internal sealed record ChangelogEntry(string Version, IReadOnlyList<string> Items);
