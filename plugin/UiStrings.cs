using System.Collections.Generic;
using System.Globalization;

namespace RhinoMCPPlugin
{
    /// <summary>
    /// Localized texts for the plugin's two interactive dialogs — mcpsetup and the
    /// interface picker — in the languages the status tray supports (English,
    /// Italian, French, German, Spanish) plus Simplified Chinese and Japanese.
    /// Pure: the caller resolves the current UI language (see
    /// <see cref="RhinoUiLanguage"/>) and passes a culture to <see cref="ForCulture"/>,
    /// so this class carries no Rhino dependency and stays unit-testable off-Rhino.
    /// </summary>
    public class UiStrings
    {
        public string AuthTitle, EnableTls, GenerateToken, Export, Clear, Close,
                      FingerprintLabel, TokenLabel, NoCertificate, NoToken,
                      ExportFolderTitle, ChangesApply,
                      InterfaceTitle, InterfaceLabel, Ok, Cancel;

        /// <summary>The table for the culture's two-letter language, English if we
        /// have no table for it (or the culture is null).</summary>
        public static UiStrings ForCulture(CultureInfo culture)
        {
            if (culture != null && Languages.TryGetValue(culture.TwoLetterISOLanguageName, out var strings))
                return strings;
            return English;
        }

        // Declared before Languages so the dictionary initializer can reference it.
        private static readonly UiStrings English = new UiStrings
        {
            AuthTitle = "RhinoMCP — Authentication",
            EnableTls = "Enable TLS (encrypted + token auth, for all connections)",
            GenerateToken = "Generate token",
            Export = "Export…",
            Clear = "Clear",
            Close = "Close",
            FingerprintLabel = "Fingerprint (export to the server):",
            TokenLabel = "Token:",
            NoCertificate = "(no certificate)",
            NoToken = "(no token)",
            ExportFolderTitle = "Destination folder for rhinomcp-auth.json",
            ChangesApply = "Changes apply immediately — the server restarts automatically.\nThen copy rhinomcp-auth.json to the server and restart the bridge.",
            InterfaceTitle = "RhinoMCP — Choose interface",
            InterfaceLabel = "Interface the MCP server listens on:",
            Ok = "OK",
            Cancel = "Cancel",
        };

        private static readonly Dictionary<string, UiStrings> Languages = new Dictionary<string, UiStrings>
        {
            ["en"] = English,
            ["it"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — Autenticazione",
                EnableTls = "Abilita TLS (cifrato + autenticazione con token, per tutte le connessioni)",
                GenerateToken = "Genera token",
                Export = "Esporta…",
                Clear = "Cancella",
                Close = "Chiudi",
                FingerprintLabel = "Impronta (esportare sul server):",
                TokenLabel = "Token:",
                NoCertificate = "(nessun certificato)",
                NoToken = "(nessun token)",
                ExportFolderTitle = "Cartella di destinazione per rhinomcp-auth.json",
                ChangesApply = "Le modifiche hanno effetto subito — il server si riavvia automaticamente.\nPoi copia rhinomcp-auth.json sul server e riavvia il bridge.",
                InterfaceTitle = "RhinoMCP — Scegli interfaccia",
                InterfaceLabel = "Interfaccia su cui il server MCP è in ascolto:",
                Ok = "OK",
                Cancel = "Annulla",
            },
            ["fr"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — Authentification",
                EnableTls = "Activer TLS (chiffré + authentification par jeton, pour toutes les connexions)",
                GenerateToken = "Générer un jeton",
                Export = "Exporter…",
                Clear = "Effacer",
                Close = "Fermer",
                FingerprintLabel = "Empreinte (à exporter vers le serveur) :",
                TokenLabel = "Jeton :",
                NoCertificate = "(aucun certificat)",
                NoToken = "(aucun jeton)",
                ExportFolderTitle = "Dossier de destination pour rhinomcp-auth.json",
                ChangesApply = "Les modifications s'appliquent immédiatement — le serveur redémarre automatiquement.\nCopiez ensuite rhinomcp-auth.json sur le serveur et redémarrez le bridge.",
                InterfaceTitle = "RhinoMCP — Choisir l'interface",
                InterfaceLabel = "Interface sur laquelle le serveur MCP écoute :",
                Ok = "OK",
                Cancel = "Annuler",
            },
            ["de"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — Authentifizierung",
                EnableTls = "TLS aktivieren (verschlüsselt + Token-Auth, für alle Verbindungen)",
                GenerateToken = "Token generieren",
                Export = "Exportieren…",
                Clear = "Löschen",
                Close = "Schließen",
                FingerprintLabel = "Fingerabdruck (auf den Server exportieren):",
                TokenLabel = "Token:",
                NoCertificate = "(kein Zertifikat)",
                NoToken = "(kein Token)",
                ExportFolderTitle = "Zielordner für rhinomcp-auth.json",
                ChangesApply = "Änderungen greifen sofort — der Server startet automatisch neu.\nDanach rhinomcp-auth.json auf den Server kopieren und die Bridge neu starten.",
                InterfaceTitle = "RhinoMCP — Schnittstelle wählen",
                InterfaceLabel = "Schnittstelle, auf der der MCP-Server lauscht:",
                Ok = "OK",
                Cancel = "Abbrechen",
            },
            ["es"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — Autenticación",
                EnableTls = "Activar TLS (cifrado + autenticación por token, para todas las conexiones)",
                GenerateToken = "Generar token",
                Export = "Exportar…",
                Clear = "Borrar",
                Close = "Cerrar",
                FingerprintLabel = "Huella (exportar al servidor):",
                TokenLabel = "Token:",
                NoCertificate = "(sin certificado)",
                NoToken = "(sin token)",
                ExportFolderTitle = "Carpeta de destino para rhinomcp-auth.json",
                ChangesApply = "Los cambios se aplican de inmediato: el servidor se reinicia automáticamente.\nLuego copia rhinomcp-auth.json en el servidor y reinicia el bridge.",
                InterfaceTitle = "RhinoMCP — Elegir interfaz",
                InterfaceLabel = "Interfaz en la que escucha el servidor MCP:",
                Ok = "OK",
                Cancel = "Cancelar",
            },
            ["zh"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — 身份验证",
                EnableTls = "启用 TLS（加密 + 令牌认证，适用于所有连接）",
                GenerateToken = "生成令牌",
                Export = "导出…",
                Clear = "清除",
                Close = "关闭",
                FingerprintLabel = "指纹（导出到服务器）：",
                TokenLabel = "令牌：",
                NoCertificate = "（无证书）",
                NoToken = "（无令牌）",
                ExportFolderTitle = "rhinomcp-auth.json 的目标文件夹",
                ChangesApply = "更改立即生效 — 服务器会自动重启。\n然后将 rhinomcp-auth.json 复制到服务器并重启桥接（bridge）。",
                InterfaceTitle = "RhinoMCP — 选择网络接口",
                InterfaceLabel = "MCP 服务器监听的网络接口：",
                Ok = "确定",
                Cancel = "取消",
            },
            ["ja"] = new UiStrings
            {
                AuthTitle = "RhinoMCP — 認証",
                EnableTls = "TLS を有効にする（暗号化＋トークン認証、すべての接続）",
                GenerateToken = "トークンを生成",
                Export = "エクスポート…",
                Clear = "消去",
                Close = "閉じる",
                FingerprintLabel = "フィンガープリント（サーバーへエクスポート）：",
                TokenLabel = "トークン：",
                NoCertificate = "（証明書なし）",
                NoToken = "（トークンなし）",
                ExportFolderTitle = "rhinomcp-auth.json の保存先フォルダー",
                ChangesApply = "変更はすぐに反映されます — サーバーは自動的に再起動します。\nその後、rhinomcp-auth.json をサーバーにコピーしてブリッジを再起動してください。",
                InterfaceTitle = "RhinoMCP — インターフェイスを選択",
                InterfaceLabel = "MCP サーバーが待ち受けるインターフェイス：",
                Ok = "OK",
                Cancel = "キャンセル",
            },
        };
    }
}
