using System.Collections.Generic;
using Dalamud.Game;

namespace Echosync.Localization;

public static class Loc
{
    private static readonly Dictionary<string, Dictionary<ClientLanguage, string>> Translations = new()
    {
        ["Enabled"] = new()
        {
            [ClientLanguage.German] = "Aktiviert",
            [ClientLanguage.French] = "Activ\u00e9",
            [ClientLanguage.Japanese] = "\u6709\u52b9",
        },
        ["Only special NPCs (Any marker above head)"] = new()
        {
            [ClientLanguage.German] = "Nur besondere NPCs (Markierung \u00fcber dem Kopf)",
            [ClientLanguage.French] = "NPCs sp\u00e9ciaux uniquement (marqueur au-dessus de la t\u00eate)",
            [ClientLanguage.Japanese] = "\u7279\u5225\u306aNPC\u306e\u307f\uff08\u982d\u4e0a\u306e\u30de\u30fc\u30ab\u30fc\uff09",
        },
        ["Connect at start"] = new()
        {
            [ClientLanguage.German] = "Beim Start verbinden",
            [ClientLanguage.French] = "Connexion au d\u00e9marrage",
            [ClientLanguage.Japanese] = "\u8d77\u52d5\u6642\u306b\u63a5\u7d9a",
        },
        ["Sync server"] = new()
        {
            [ClientLanguage.German] = "Sync-Server",
            [ClientLanguage.French] = "Serveur de synchronisation",
            [ClientLanguage.Japanese] = "\u540c\u671f\u30b5\u30fc\u30d0\u30fc",
        },
        ["Sync channel"] = new()
        {
            [ClientLanguage.German] = "Sync-Kanal",
            [ClientLanguage.French] = "Canal de synchronisation",
            [ClientLanguage.Japanese] = "\u540c\u671f\u30c1\u30e3\u30f3\u30cd\u30eb",
        },
        ["Sync password"] = new()
        {
            [ClientLanguage.German] = "Sync-Passwort",
            [ClientLanguage.French] = "Mot de passe de synchronisation",
            [ClientLanguage.Japanese] = "\u540c\u671f\u30d1\u30b9\u30ef\u30fc\u30c9",
        },
        ["Connect"] = new()
        {
            [ClientLanguage.German] = "Verbinden",
            [ClientLanguage.French] = "Connecter",
            [ClientLanguage.Japanese] = "\u63a5\u7d9a",
        },
        ["Disconnect"] = new()
        {
            [ClientLanguage.German] = "Trennen",
            [ClientLanguage.French] = "D\u00e9connecter",
            [ClientLanguage.Japanese] = "\u5207\u65ad",
        },
        ["Show debug logs"] = new()
        {
            [ClientLanguage.German] = "Debug-Logs anzeigen",
            [ClientLanguage.French] = "Afficher les logs de d\u00e9bogage",
            [ClientLanguage.Japanese] = "\u30c7\u30d0\u30c3\u30b0\u30ed\u30b0\u3092\u8868\u793a",
        },
        ["Show error logs"] = new()
        {
            [ClientLanguage.German] = "Fehler-Logs anzeigen",
            [ClientLanguage.French] = "Afficher les logs d'erreurs",
            [ClientLanguage.Japanese] = "\u30a8\u30e9\u30fc\u30ed\u30b0\u3092\u8868\u793a",
        },
        ["Always jump to bottom"] = new()
        {
            [ClientLanguage.German] = "Immer nach unten springen",
            [ClientLanguage.French] = "Toujours aller en bas",
            [ClientLanguage.Japanese] = "\u5e38\u306b\u4e0b\u90e8\u3078\u30b8\u30e3\u30f3\u30d7",
        },
        ["Show ID 0 entries"] = new()
        {
            [ClientLanguage.German] = "ID-0-Eintr\u00e4ge anzeigen",
            [ClientLanguage.French] = "Afficher les entr\u00e9es ID 0",
            [ClientLanguage.Japanese] = "ID 0 \u306e\u30a8\u30f3\u30c8\u30ea\u30fc\u3092\u8868\u793a",
        },
        ["General"] = new()
        {
            [ClientLanguage.German] = "Allgemein",
            [ClientLanguage.French] = "G\u00e9n\u00e9ral",
            [ClientLanguage.Japanese] = "\u4e00\u822c",
        },
        ["Logs"] = new()
        {
            [ClientLanguage.German] = "Protokolle",
            [ClientLanguage.French] = "Journaux",
            [ClientLanguage.Japanese] = "\u30ed\u30b0",
        },
        ["Filter Options"] = new()
        {
            [ClientLanguage.German] = "Filteroptionen",
            [ClientLanguage.French] = "Options de filtre",
            [ClientLanguage.Japanese] = "\u30d5\u30a3\u30eb\u30bf\u30fc\u30aa\u30d7\u30b7\u30e7\u30f3",
        },
        ["No log entries."] = new()
        {
            [ClientLanguage.German] = "Keine Protokolleintr\u00e4ge.",
            [ClientLanguage.French] = "Aucune entr\u00e9e de journal.",
            [ClientLanguage.Japanese] = "\u30ed\u30b0\u30a8\u30f3\u30c8\u30ea\u30fc\u304c\u3042\u308a\u307e\u305b\u3093\u3002",
        },
        ["Status"] = new()
        {
            [ClientLanguage.German] = "Status",
            [ClientLanguage.French] = "Statut",
            [ClientLanguage.Japanese] = "\u72b6\u614b",
        },
        ["Disconnected"] = new()
        {
            [ClientLanguage.German] = "Getrennt",
            [ClientLanguage.French] = "D\u00e9connect\u00e9",
            [ClientLanguage.Japanese] = "\u672a\u63a5\u7d9a",
        },
        ["Connecting"] = new()
        {
            [ClientLanguage.German] = "Verbinde ...",
            [ClientLanguage.French] = "Connexion ...",
            [ClientLanguage.Japanese] = "\u63a5\u7d9a\u4e2d",
        },
        ["Joining channel"] = new()
        {
            [ClientLanguage.German] = "Trete dem Kanal bei ...",
            [ClientLanguage.French] = "Connexion au canal ...",
            [ClientLanguage.Japanese] = "\u30c1\u30e3\u30f3\u30cd\u30eb\u306b\u53c2\u52a0\u4e2d",
        },
        ["Connected"] = new()
        {
            [ClientLanguage.German] = "Verbunden",
            [ClientLanguage.French] = "Connect\u00e9",
            [ClientLanguage.Japanese] = "\u63a5\u7d9a\u6e08\u307f",
        },
        ["Waiting to reconnect"] = new()
        {
            [ClientLanguage.German] = "Warte auf erneute Verbindung",
            [ClientLanguage.French] = "En attente de reconnexion",
            [ClientLanguage.Japanese] = "\u518d\u63a5\u7d9a\u5f85\u3061",
        },
        ["Failed"] = new()
        {
            [ClientLanguage.German] = "Fehlgeschlagen",
            [ClientLanguage.French] = "\u00c9chec",
            [ClientLanguage.Japanese] = "\u5931\u6557",
        },
        ["Continuing without waiting for the group."] = new()
        {
            [ClientLanguage.German] = "Es geht weiter, ohne auf die Gruppe zu warten.",
            [ClientLanguage.French] = "On continue sans attendre le groupe.",
            [ClientLanguage.Japanese] = "\u30b0\u30eb\u30fc\u30d7\u3092\u5f85\u305f\u305a\u306b\u9032\u307f\u307e\u3059\u3002",
        },
        ["Nothing to continue: you are not waiting for the group."] = new()
        {
            [ClientLanguage.German] = "Nichts fortzusetzen: Du wartest gerade nicht auf die Gruppe.",
            [ClientLanguage.French] = "Rien \u00e0 continuer : vous n'attendez pas le groupe.",
            [ClientLanguage.Japanese] = "\u7d9a\u884c\u3059\u308b\u3082\u306e\u306f\u3042\u308a\u307e\u305b\u3093\u3002\u30b0\u30eb\u30fc\u30d7\u3092\u5f85\u3063\u3066\u3044\u307e\u305b\u3093\u3002",
        },
        ["Toggles the config window. /es continue stops waiting for the group."] = new()
        {
            [ClientLanguage.German] = "\u00d6ffnet oder schlie\u00dft das Einstellungsfenster. /es continue wartet nicht l\u00e4nger auf die Gruppe.",
            [ClientLanguage.French] = "Ouvre ou ferme la fen\u00eatre de configuration. /es continue cesse d'attendre le groupe.",
            [ClientLanguage.Japanese] = "\u8a2d\u5b9a\u30a6\u30a3\u30f3\u30c9\u30a6\u3092\u958b\u9589\u3057\u307e\u3059\u3002/es continue \u3067\u30b0\u30eb\u30fc\u30d7\u306e\u5f85\u6a5f\u3092\u3084\u3081\u307e\u3059\u3002",
        },
    };

    private static ClientLanguage _language = ClientLanguage.English;

    public static void Initialize(ClientLanguage language) => _language = language;

    public static string S(string english)
    {
        if (_language == ClientLanguage.English) return english;
        if (Translations.TryGetValue(english, out var translations) && translations.TryGetValue(_language, out var translated))
            return translated;
        return english;
    }
}
