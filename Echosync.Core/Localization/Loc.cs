using System.Globalization;
using Echosync.Core.Game;

namespace Echosync.Core.Localization;

public static class Loc
{
    private static readonly Dictionary<string, Dictionary<GameLanguage, string>> Translations = new()
    {
        ["Enabled"] = new()
        {
            [GameLanguage.German] = "Aktiviert",
            [GameLanguage.French] = "Activ\u00e9",
            [GameLanguage.Japanese] = "\u6709\u52b9",
        },
        ["Only special NPCs (Any marker above head)"] = new()
        {
            [GameLanguage.German] = "Nur besondere NPCs (Markierung \u00fcber dem Kopf)",
            [GameLanguage.French] = "NPCs sp\u00e9ciaux uniquement (marqueur au-dessus de la t\u00eate)",
            [GameLanguage.Japanese] = "\u7279\u5225\u306aNPC\u306e\u307f\uff08\u982d\u4e0a\u306e\u30de\u30fc\u30ab\u30fc\uff09",
        },
        ["Connect at start"] = new()
        {
            [GameLanguage.German] = "Beim Start verbinden",
            [GameLanguage.French] = "Connexion au d\u00e9marrage",
            [GameLanguage.Japanese] = "\u8d77\u52d5\u6642\u306b\u63a5\u7d9a",
        },
        ["Sync server"] = new()
        {
            [GameLanguage.German] = "Sync-Server",
            [GameLanguage.French] = "Serveur de synchronisation",
            [GameLanguage.Japanese] = "\u540c\u671f\u30b5\u30fc\u30d0\u30fc",
        },
        ["Sync channel"] = new()
        {
            [GameLanguage.German] = "Sync-Kanal",
            [GameLanguage.French] = "Canal de synchronisation",
            [GameLanguage.Japanese] = "\u540c\u671f\u30c1\u30e3\u30f3\u30cd\u30eb",
        },
        ["Sync password"] = new()
        {
            [GameLanguage.German] = "Sync-Passwort",
            [GameLanguage.French] = "Mot de passe de synchronisation",
            [GameLanguage.Japanese] = "\u540c\u671f\u30d1\u30b9\u30ef\u30fc\u30c9",
        },
        ["Connect"] = new()
        {
            [GameLanguage.German] = "Verbinden",
            [GameLanguage.French] = "Connecter",
            [GameLanguage.Japanese] = "\u63a5\u7d9a",
        },
        ["Disconnect"] = new()
        {
            [GameLanguage.German] = "Trennen",
            [GameLanguage.French] = "D\u00e9connecter",
            [GameLanguage.Japanese] = "\u5207\u65ad",
        },
        ["Show debug logs"] = new()
        {
            [GameLanguage.German] = "Debug-Logs anzeigen",
            [GameLanguage.French] = "Afficher les logs de d\u00e9bogage",
            [GameLanguage.Japanese] = "\u30c7\u30d0\u30c3\u30b0\u30ed\u30b0\u3092\u8868\u793a",
        },
        ["Show error logs"] = new()
        {
            [GameLanguage.German] = "Fehler-Logs anzeigen",
            [GameLanguage.French] = "Afficher les logs d'erreurs",
            [GameLanguage.Japanese] = "\u30a8\u30e9\u30fc\u30ed\u30b0\u3092\u8868\u793a",
        },
        ["Always jump to bottom"] = new()
        {
            [GameLanguage.German] = "Immer nach unten springen",
            [GameLanguage.French] = "Toujours aller en bas",
            [GameLanguage.Japanese] = "\u5e38\u306b\u4e0b\u90e8\u3078\u30b8\u30e3\u30f3\u30d7",
        },
        ["Show ID 0 entries"] = new()
        {
            [GameLanguage.German] = "ID-0-Eintr\u00e4ge anzeigen",
            [GameLanguage.French] = "Afficher les entr\u00e9es ID 0",
            [GameLanguage.Japanese] = "ID 0 \u306e\u30a8\u30f3\u30c8\u30ea\u30fc\u3092\u8868\u793a",
        },
        ["General"] = new()
        {
            [GameLanguage.German] = "Allgemein",
            [GameLanguage.French] = "G\u00e9n\u00e9ral",
            [GameLanguage.Japanese] = "\u4e00\u822c",
        },
        ["No log entries."] = new()
        {
            [GameLanguage.German] = "Keine Protokolleintr\u00e4ge.",
            [GameLanguage.French] = "Aucune entr\u00e9e de journal.",
            [GameLanguage.Japanese] = "\u30ed\u30b0\u30a8\u30f3\u30c8\u30ea\u30fc\u304c\u3042\u308a\u307e\u305b\u3093\u3002",
        },
        ["Disconnected"] = new()
        {
            [GameLanguage.German] = "Getrennt",
            [GameLanguage.French] = "D\u00e9connect\u00e9",
            [GameLanguage.Japanese] = "\u672a\u63a5\u7d9a",
        },
        ["Connecting"] = new()
        {
            [GameLanguage.German] = "Verbinde ...",
            [GameLanguage.French] = "Connexion ...",
            [GameLanguage.Japanese] = "\u63a5\u7d9a\u4e2d",
        },
        ["Joining channel"] = new()
        {
            [GameLanguage.German] = "Trete dem Kanal bei ...",
            [GameLanguage.French] = "Connexion au canal ...",
            [GameLanguage.Japanese] = "\u30c1\u30e3\u30f3\u30cd\u30eb\u306b\u53c2\u52a0\u4e2d",
        },
        ["Connected"] = new()
        {
            [GameLanguage.German] = "Verbunden",
            [GameLanguage.French] = "Connect\u00e9",
            [GameLanguage.Japanese] = "\u63a5\u7d9a\u6e08\u307f",
        },
        ["Waiting to reconnect"] = new()
        {
            [GameLanguage.German] = "Warte auf erneute Verbindung",
            [GameLanguage.French] = "En attente de reconnexion",
            [GameLanguage.Japanese] = "\u518d\u63a5\u7d9a\u5f85\u3061",
        },
        ["Failed"] = new()
        {
            [GameLanguage.German] = "Fehlgeschlagen",
            [GameLanguage.French] = "\u00c9chec",
            [GameLanguage.Japanese] = "\u5931\u6557",
        },
        ["Continuing without waiting for the group."] = new()
        {
            [GameLanguage.German] = "Es geht weiter, ohne auf die Gruppe zu warten.",
            [GameLanguage.French] = "On continue sans attendre le groupe.",
            [GameLanguage.Japanese] = "\u30b0\u30eb\u30fc\u30d7\u3092\u5f85\u305f\u305a\u306b\u9032\u307f\u307e\u3059\u3002",
        },
        ["Nothing to continue: you are not waiting for the group."] = new()
        {
            [GameLanguage.German] = "Nichts fortzusetzen: Du wartest gerade nicht auf die Gruppe.",
            [GameLanguage.French] = "Rien \u00e0 continuer : vous n'attendez pas le groupe.",
            [GameLanguage.Japanese] = "\u7d9a\u884c\u3059\u308b\u3082\u306e\u306f\u3042\u308a\u307e\u305b\u3093\u3002\u30b0\u30eb\u30fc\u30d7\u3092\u5f85\u3063\u3066\u3044\u307e\u305b\u3093\u3002",
        },
        ["Connected to {0}"] = new()
        {
            [GameLanguage.German] = "Verbunden mit {0}",
            [GameLanguage.French] = "Connect\u00e9 \u00e0 {0}",
            [GameLanguage.Japanese] = "{0} \u306b\u63a5\u7d9a\u6e08\u307f",
        },
        ["Cutscene skip in this channel: free (everyone skips alone)"] = new()
        {
            [GameLanguage.German] = "Zwischensequenzen in diesem Kanal: frei (jeder \u00fcberspringt allein)",
            [GameLanguage.French] = "Passer les cin\u00e9matiques dans ce canal : libre (chacun passe seul)",
            [GameLanguage.Japanese] = "\u3053\u306e\u30c1\u30e3\u30f3\u30cd\u30eb\u306e\u30e0\u30fc\u30d3\u30fc\u30b9\u30ad\u30c3\u30d7\uff1a\u81ea\u7531\uff08\u5404\u81ea\u3067\u30b9\u30ad\u30c3\u30d7\uff09",
        },
        ["Cutscene skip in this channel: synced (everyone skips together)"] = new()
        {
            [GameLanguage.German] = "Zwischensequenzen in diesem Kanal: synchron (alle \u00fcberspringen gemeinsam)",
            [GameLanguage.French] = "Passer les cin\u00e9matiques dans ce canal : synchronis\u00e9 (tout le monde passe ensemble)",
            [GameLanguage.Japanese] = "\u3053\u306e\u30c1\u30e3\u30f3\u30cd\u30eb\u306e\u30e0\u30fc\u30d3\u30fc\u30b9\u30ad\u30c3\u30d7\uff1a\u540c\u671f\uff08\u5168\u54e1\u4e00\u7dd2\u306b\u30b9\u30ad\u30c3\u30d7\uff09",
        },
        ["The server does not support this plugin version. Update the plugin or use another server."] = new()
        {
            [GameLanguage.German] = "Der Server unterst\u00fctzt diese Plugin-Version nicht. Aktualisiere das Plugin oder nutze einen anderen Server.",
            [GameLanguage.French] = "Le serveur ne prend pas en charge cette version du plugin. Mettez le plugin \u00e0 jour ou utilisez un autre serveur.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u306f\u3053\u306e\u30d7\u30e9\u30b0\u30a4\u30f3\u306e\u30d0\u30fc\u30b8\u30e7\u30f3\u306b\u5bfe\u5fdc\u3057\u3066\u3044\u307e\u305b\u3093\u3002\u30d7\u30e9\u30b0\u30a4\u30f3\u3092\u66f4\u65b0\u3059\u308b\u304b\u3001\u5225\u306e\u30b5\u30fc\u30d0\u30fc\u3092\u4f7f\u7528\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["Wrong password, or the password is not 1-64 characters."] = new()
        {
            [GameLanguage.German] = "Falsches Passwort, oder das Passwort hat nicht 1-64 Zeichen.",
            [GameLanguage.French] = "Mot de passe incorrect, ou le mot de passe ne fait pas 1 \u00e0 64 caract\u00e8res.",
            [GameLanguage.Japanese] = "\u30d1\u30b9\u30ef\u30fc\u30c9\u304c\u9593\u9055\u3063\u3066\u3044\u308b\u304b\u30011\uff5e64\u6587\u5b57\u3067\u306f\u3042\u308a\u307e\u305b\u3093\u3002",
        },
        ["The channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -."] = new()
        {
            [GameLanguage.German] = "Der Kanalname muss aus 1-32 Zeichen A-Z, a-z, 0-9, _ oder - bestehen.",
            [GameLanguage.French] = "Le nom du canal doit comporter 1 \u00e0 32 caract\u00e8res parmi A-Z, a-z, 0-9, _ ou -.",
            [GameLanguage.Japanese] = "\u30c1\u30e3\u30f3\u30cd\u30eb\u540d\u306f A-Z\u3001a-z\u30010-9\u3001_\u3001- \u306e1\uff5e32\u6587\u5b57\u306b\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["Too many failed joins from your network. Retrying automatically."] = new()
        {
            [GameLanguage.German] = "Zu viele fehlgeschlagene Beitritte aus deinem Netzwerk. Neuer Versuch erfolgt automatisch.",
            [GameLanguage.French] = "Trop de connexions \u00e9chou\u00e9es depuis votre r\u00e9seau. Nouvelle tentative automatique.",
            [GameLanguage.Japanese] = "\u304a\u4f7f\u3044\u306e\u30cd\u30c3\u30c8\u30ef\u30fc\u30af\u304b\u3089\u306e\u53c2\u52a0\u5931\u6557\u304c\u591a\u3059\u304e\u307e\u3059\u3002\u81ea\u52d5\u7684\u306b\u518d\u8a66\u884c\u3057\u307e\u3059\u3002",
        },
        ["The server did not accept your ready state."] = new()
        {
            [GameLanguage.German] = "Der Server hat deine Bereitschaft nicht angenommen.",
            [GameLanguage.French] = "Le serveur n'a pas accept\u00e9 votre \u00e9tat pr\u00eat.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u6e96\u5099\u5b8c\u4e86\u306e\u72b6\u614b\u3092\u53d7\u3051\u4ed8\u3051\u307e\u305b\u3093\u3067\u3057\u305f\u3002",
        },
        ["The server says you are not in a channel."] = new()
        {
            [GameLanguage.German] = "Laut Server bist du in keinem Kanal.",
            [GameLanguage.French] = "Selon le serveur, vous n'\u00eates dans aucun canal.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u306b\u3088\u308b\u3068\u3001\u30c1\u30e3\u30f3\u30cd\u30eb\u306b\u53c2\u52a0\u3057\u3066\u3044\u307e\u305b\u3093\u3002",
        },
        ["The server rejected a message from this plugin."] = new()
        {
            [GameLanguage.German] = "Der Server hat eine Nachricht dieses Plugins abgelehnt.",
            [GameLanguage.French] = "Le serveur a refus\u00e9 un message de ce plugin.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u3053\u306e\u30d7\u30e9\u30b0\u30a4\u30f3\u304b\u3089\u306e\u30e1\u30c3\u30bb\u30fc\u30b8\u3092\u62d2\u5426\u3057\u307e\u3057\u305f\u3002",
        },
        ["The server speaks a different protocol version. Update the plugin or the server."] = new()
        {
            [GameLanguage.German] = "Der Server nutzt eine andere Protokollversion. Aktualisiere das Plugin oder den Server.",
            [GameLanguage.French] = "Le serveur utilise une autre version du protocole. Mettez \u00e0 jour le plugin ou le serveur.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u306e\u30d7\u30ed\u30c8\u30b3\u30eb\u30d0\u30fc\u30b8\u30e7\u30f3\u304c\u7570\u306a\u308a\u307e\u3059\u3002\u30d7\u30e9\u30b0\u30a4\u30f3\u307e\u305f\u306f\u30b5\u30fc\u30d0\u30fc\u3092\u66f4\u65b0\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["The server closed the connection because of an invalid message."] = new()
        {
            [GameLanguage.German] = "Der Server hat die Verbindung wegen einer ung\u00fcltigen Nachricht getrennt.",
            [GameLanguage.French] = "Le serveur a ferm\u00e9 la connexion \u00e0 cause d'un message invalide.",
            [GameLanguage.Japanese] = "\u7121\u52b9\u306a\u30e1\u30c3\u30bb\u30fc\u30b8\u306e\u305f\u3081\u3001\u30b5\u30fc\u30d0\u30fc\u304c\u63a5\u7d9a\u3092\u9589\u3058\u307e\u3057\u305f\u3002",
        },
        ["This member connected again from another client."] = new()
        {
            [GameLanguage.German] = "Dieses Mitglied hat sich von einem anderen Client erneut verbunden.",
            [GameLanguage.French] = "Ce membre s'est reconnect\u00e9 depuis un autre client.",
            [GameLanguage.Japanese] = "\u3053\u306e\u30e1\u30f3\u30d0\u30fc\u306f\u5225\u306e\u30af\u30e9\u30a4\u30a2\u30f3\u30c8\u304b\u3089\u518d\u63a5\u7d9a\u3057\u307e\u3057\u305f\u3002",
        },
        ["The server is shutting down."] = new()
        {
            [GameLanguage.German] = "Der Server wird heruntergefahren.",
            [GameLanguage.French] = "Le serveur s'arr\u00eate.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u3092\u30b7\u30e3\u30c3\u30c8\u30c0\u30a6\u30f3\u3057\u3066\u3044\u307e\u3059\u3002",
        },
        ["The server closed the idle connection."] = new()
        {
            [GameLanguage.German] = "Der Server hat die inaktive Verbindung getrennt.",
            [GameLanguage.French] = "Le serveur a ferm\u00e9 la connexion inactive.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u7121\u64cd\u4f5c\u306e\u63a5\u7d9a\u3092\u9589\u3058\u307e\u3057\u305f\u3002",
        },
        ["The connection was too slow and the server closed it."] = new()
        {
            [GameLanguage.German] = "Die Verbindung war zu langsam und der Server hat sie getrennt.",
            [GameLanguage.French] = "La connexion \u00e9tait trop lente et le serveur l'a ferm\u00e9e.",
            [GameLanguage.Japanese] = "\u63a5\u7d9a\u304c\u9045\u3059\u304e\u305f\u305f\u3081\u3001\u30b5\u30fc\u30d0\u30fc\u304c\u63a5\u7d9a\u3092\u9589\u3058\u307e\u3057\u305f\u3002",
        },
        ["The server did not answer in time."] = new()
        {
            [GameLanguage.German] = "Der Server hat nicht rechtzeitig geantwortet.",
            [GameLanguage.French] = "Le serveur n'a pas r\u00e9pondu \u00e0 temps.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u6642\u9593\u5185\u306b\u5fdc\u7b54\u3057\u307e\u305b\u3093\u3067\u3057\u305f\u3002",
        },
        ["The server refused the connection. Check the server address."] = new()
        {
            [GameLanguage.German] = "Der Server hat die Verbindung abgelehnt. Pr\u00fcfe die Serveradresse.",
            [GameLanguage.French] = "Le serveur a refus\u00e9 la connexion. V\u00e9rifiez l'adresse du serveur.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u63a5\u7d9a\u3092\u62d2\u5426\u3057\u307e\u3057\u305f\u3002\u30b5\u30fc\u30d0\u30fc\u30a2\u30c9\u30ec\u30b9\u3092\u78ba\u8a8d\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["The server stopped responding."] = new()
        {
            [GameLanguage.German] = "Der Server antwortet nicht mehr.",
            [GameLanguage.French] = "Le serveur ne r\u00e9pond plus.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u304c\u5fdc\u7b54\u3057\u306a\u304f\u306a\u308a\u307e\u3057\u305f\u3002",
        },
        ["The server address is not valid."] = new()
        {
            [GameLanguage.German] = "Die Serveradresse ist ung\u00fcltig.",
            [GameLanguage.French] = "L'adresse du serveur n'est pas valide.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u30a2\u30c9\u30ec\u30b9\u304c\u7121\u52b9\u3067\u3059\u3002",
        },
        ["The server cannot be reached. Check the address and your network."] = new()
        {
            [GameLanguage.German] = "Der Server ist nicht erreichbar. Pr\u00fcfe die Adresse und dein Netzwerk.",
            [GameLanguage.French] = "Le serveur est injoignable. V\u00e9rifiez l'adresse et votre r\u00e9seau.",
            [GameLanguage.Japanese] = "\u30b5\u30fc\u30d0\u30fc\u306b\u63a5\u7d9a\u3067\u304d\u307e\u305b\u3093\u3002\u30a2\u30c9\u30ec\u30b9\u3068\u30cd\u30c3\u30c8\u30ef\u30fc\u30af\u3092\u78ba\u8a8d\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["Anonymous"] = new()
        {
            [GameLanguage.German] = "Anonym",
            [GameLanguage.French] = "Anonyme",
            [GameLanguage.Japanese] = "\u533f\u540d",
        },
        ["+{0} more"] = new()
        {
            [GameLanguage.German] = "+{0} weitere",
            [GameLanguage.French] = "+{0} de plus",
            [GameLanguage.Japanese] = "\u4ed6{0}\u4eba",
        },
        ["(you)"] = new()
        {
            [GameLanguage.German] = "(du)",
            [GameLanguage.French] = "(vous)",
            [GameLanguage.Japanese] = "\uff08\u3042\u306a\u305f\uff09",
        },
        ["{0}/{1} ready"] = new()
        {
            [GameLanguage.German] = "{0}/{1} bereit",
            [GameLanguage.French] = "{0}/{1} pr\u00eats",
            [GameLanguage.Japanese] = "{0}/{1} \u6e96\u5099\u5b8c\u4e86",
        },
        ["Behind: {0}"] = new()
        {
            [GameLanguage.German] = "Hinterher: {0}",
            [GameLanguage.French] = "En retard : {0}",
            [GameLanguage.Japanese] = "\u9045\u308c\u3066\u3044\u308b\uff1a{0}",
        },
        ["Ahead: {0}"] = new()
        {
            [GameLanguage.German] = "Voraus: {0}",
            [GameLanguage.French] = "En avance : {0}",
            [GameLanguage.Japanese] = "\u5148\u884c\u3057\u3066\u3044\u308b\uff1a{0}",
        },
        ["Elsewhere in this dialogue: {0}"] = new()
        {
            [GameLanguage.German] = "An anderer Stelle in diesem Dialog: {0}",
            [GameLanguage.French] = "Ailleurs dans ce dialogue : {0}",
            [GameLanguage.Japanese] = "\u3053\u306e\u4f1a\u8a71\u306e\u5225\u306e\u5834\u6240\uff1a{0}",
        },
        ["Waiting for {0} nearby players: {1} s"] = new()
        {
            [GameLanguage.German] = "Warte auf {0} Spieler in der N\u00e4he: {1} s",
            [GameLanguage.French] = "En attente de {0} joueurs \u00e0 proximit\u00e9 : {1} s",
            [GameLanguage.Japanese] = "\u8fd1\u304f\u306e\u30d7\u30ec\u30a4\u30e4\u30fc{0}\u4eba\u3092\u5f85\u3063\u3066\u3044\u307e\u3059\uff1a{1}\u79d2",
        },
        ["Waiting for skip: {0}/{1}"] = new()
        {
            [GameLanguage.German] = "Warte auf Skip: {0}/{1}",
            [GameLanguage.French] = "En attente du passage : {0}/{1}",
            [GameLanguage.Japanese] = "\u30b9\u30ad\u30c3\u30d7\u5f85\u3061\uff1a{0}/{1}",
        },
        ["Continue without waiting"] = new()
        {
            [GameLanguage.German] = "Ohne Warten fortfahren",
            [GameLanguage.French] = "Continuer sans attendre",
            [GameLanguage.Japanese] = "\u5f85\u305f\u305a\u306b\u9032\u3080",
        },
        ["The password must be 1-64 characters."] = new()
        {
            [GameLanguage.German] = "Das Passwort muss 1-64 Zeichen haben.",
            [GameLanguage.French] = "Le mot de passe doit comporter 1 \u00e0 64 caract\u00e8res.",
            [GameLanguage.Japanese] = "\u30d1\u30b9\u30ef\u30fc\u30c9\u306f1\uff5e64\u6587\u5b57\u306b\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
        },
        ["Saved. The cutscene skip mode applies when a channel is created."] = new()
        {
            [GameLanguage.German] = "Gespeichert. Der Modus f\u00fcr Zwischensequenzen gilt, wenn ein Kanal erstellt wird.",
            [GameLanguage.French] = "Enregistr\u00e9. Le mode de passage des cin\u00e9matiques s'applique \u00e0 la cr\u00e9ation d'un canal.",
            [GameLanguage.Japanese] = "\u4fdd\u5b58\u3057\u307e\u3057\u305f\u3002\u30e0\u30fc\u30d3\u30fc\u30b9\u30ad\u30c3\u30d7\u306e\u30e2\u30fc\u30c9\u306f\u30c1\u30e3\u30f3\u30cd\u30eb\u4f5c\u6210\u6642\u306b\u9069\u7528\u3055\u308c\u307e\u3059\u3002",
        },
        ["Display name"] = new()
        {
            [GameLanguage.German] = "Anzeigename",
            [GameLanguage.French] = "Nom affich\u00e9",
            [GameLanguage.Japanese] = "\u8868\u793a\u540d",
        },
        ["Synced cutscene skip (used when you create a channel)"] = new()
        {
            [GameLanguage.German] = "Synchronisiertes \u00dcberspringen von Zwischensequenzen (gilt beim Erstellen eines Kanals)",
            [GameLanguage.French] = "Passage synchronis\u00e9 des cin\u00e9matiques (utilis\u00e9 \u00e0 la cr\u00e9ation d'un canal)",
            [GameLanguage.Japanese] = "\u30e0\u30fc\u30d3\u30fc\u30b9\u30ad\u30c3\u30d7\u3092\u540c\u671f\uff08\u30c1\u30e3\u30f3\u30cd\u30eb\u4f5c\u6210\u6642\u306b\u4f7f\u7528\uff09",
        },
        ["Apply"] = new()
        {
            [GameLanguage.German] = "\u00dcbernehmen",
            [GameLanguage.French] = "Appliquer",
            [GameLanguage.Japanese] = "\u9069\u7528",
        },
        ["Revert"] = new()
        {
            [GameLanguage.German] = "Zur\u00fccksetzen",
            [GameLanguage.French] = "Annuler les modifications",
            [GameLanguage.Japanese] = "\u5143\u306b\u623b\u3059",
        },
        ["Open log"] = new()
        {
            [GameLanguage.German] = "Log \u00f6ffnen",
            [GameLanguage.French] = "Ouvrir le journal",
            [GameLanguage.Japanese] = "\u30ed\u30b0\u3092\u958b\u304f",
        },
        ["Channel members"] = new()
        {
            [GameLanguage.German] = "Kanalmitglieder",
            [GameLanguage.French] = "Membres du canal",
            [GameLanguage.Japanese] = "\u30c1\u30e3\u30f3\u30cd\u30eb\u30e1\u30f3\u30d0\u30fc",
        },
        ["Status: {0}"] = new()
        {
            [GameLanguage.German] = "Status: {0}",
            [GameLanguage.French] = "Statut : {0}",
            [GameLanguage.Japanese] = "\u72b6\u614b: {0}",
        },
        ["Sync"] = new()
        {
            [GameLanguage.German] = "Sync",
            [GameLanguage.French] = "Synchro",
            [GameLanguage.Japanese] = "\u540c\u671f",
        },
        ["Timestamp"] = new()
        {
            [GameLanguage.German] = "Zeit",
            [GameLanguage.French] = "Heure",
            [GameLanguage.Japanese] = "\u6642\u523b",
        },
        ["Method"] = new()
        {
            [GameLanguage.German] = "Methode",
            [GameLanguage.French] = "M\u00e9thode",
            [GameLanguage.Japanese] = "\u30e1\u30bd\u30c3\u30c9",
        },
        ["Message"] = new()
        {
            [GameLanguage.German] = "Nachricht",
            [GameLanguage.French] = "Message",
            [GameLanguage.Japanese] = "\u30e1\u30c3\u30bb\u30fc\u30b8",
        },
        ["ID"] = new()
        {
            [GameLanguage.German] = "ID",
            [GameLanguage.French] = "ID",
            [GameLanguage.Japanese] = "ID",
        },
        ["Filter"] = new()
        {
            [GameLanguage.German] = "Filter",
            [GameLanguage.French] = "Filtre",
            [GameLanguage.Japanese] = "\u30d5\u30a3\u30eb\u30bf\u30fc",
        },
        ["Toggles the main window. /es log toggles the log window, /es continue stops waiting for the group."] = new()
        {
            [GameLanguage.German] = "\u00d6ffnet oder schlie\u00dft das Hauptfenster. /es log \u00f6ffnet oder schlie\u00dft das Log-Fenster, /es continue wartet nicht l\u00e4nger auf die Gruppe.",
            [GameLanguage.French] = "Ouvre ou ferme la fen\u00eatre principale. /es log ouvre ou ferme le journal, /es continue cesse d'attendre le groupe.",
            [GameLanguage.Japanese] = "\u30e1\u30a4\u30f3\u30a6\u30a3\u30f3\u30c9\u30a6\u3092\u958b\u9589\u3057\u307e\u3059\u3002/es log \u3067\u30ed\u30b0\u30a6\u30a3\u30f3\u30c9\u30a6\u3092\u958b\u9589\u3057\u3001/es continue \u3067\u30b0\u30eb\u30fc\u30d7\u3092\u5f85\u305f\u305a\u306b\u9032\u307f\u307e\u3059\u3002",
        },
    };

    private static GameLanguage _language = GameLanguage.English;

    public static void Initialize(GameLanguage language) => _language = language;

    public static string S(string english)
    {
        if (_language == GameLanguage.English) return english;
        if (Translations.TryGetValue(english, out var translations) && translations.TryGetValue(_language, out var translated))
            return translated;
        return english;
    }

    public static string F(string english, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, S(english), args);

    public static IReadOnlyDictionary<string, Dictionary<GameLanguage, string>> All => Translations;
}
