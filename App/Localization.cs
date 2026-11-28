using System;
using System.Collections.Generic;
using System.Globalization;

namespace PredatorColdEcoApp
{
    public static class L10n
    {
        public static readonly string[] SupportedCodes = { "auto", "en", "es", "fr", "de", "pt", "pl", "ja", "zh" };
        public static readonly string[] SupportedLabels = {
            "Auto (Windows)", "English", "Español", "Français", "Deutsch", "Português", "Polski", "日本語", "中文 (简体)"
        };

        private static string _lang = "en";

        public static void SetLanguage(string code)
        {
            if (string.IsNullOrEmpty(code) || code == "auto")
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
                _lang = Dict.ContainsKey(iso) ? iso : "en";
            }
            else
            {
                _lang = Dict.ContainsKey(code) ? code : "en";
            }
        }

        public static string T(string key)
        {
            Dictionary<string, string> d;
            if (Dict.TryGetValue(_lang, out d) && d.ContainsKey(key)) return d[key];
            if (Dict["en"].ContainsKey(key)) return Dict["en"][key];
            return key;
        }

        private static readonly Dictionary<string, Dictionary<string, string>> Dict = new Dictionary<string, Dictionary<string, string>>
        {
            { "en", new Dictionary<string, string> {
                {"nav_dash", "Dashboard"}, {"nav_custom", "Custom Tuning"}, {"nav_light", "Lighting"}, {"nav_apps", "App Rules"},
                {"nav_settings", "Settings"}, {"nav_about", "About"},
                {"auto_sync", "Auto-Sync with Mode Button"},
                {"card_tel", "LIVE SYSTEM TELEMETRY"}, {"card_ctrl", "PROFILE OVERRIDES & ACTIONS"}, {"card_log", "ACTIVITY LOG"},
                {"lbl_pwr", "Power Source:"}, {"lbl_bat", "Battery Rate / Health:"}, {"lbl_mode", "PredatorSense Mode:"},
                {"lbl_ov", "Power Overlay:"}, {"lbl_temp", "System / CPU Temp:"}, {"lbl_boost", "CPU Boost Mode:"},
                {"lbl_freq", "Max Freq (P / E):"}, {"lbl_sched", "Thread Scheduling:"}, {"lbl_gpu", "dGPU State / Temp:"},
                {"lbl_nvapi", "NVAPI Processes:"}, {"lbl_sess", "Session Summary:"},
                {"btn_eco", "Cold Eco"}, {"btn_daily", "Cool Daily"}, {"btn_game", "Cool Gaming"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Defaults"}, {"btn_widget", "Mini Widget"}, {"btn_save_apply", "Save & Apply Now"},
                {"btn_save", "Save Settings"}, {"btn_clear_log", "Clear Log"}
            }},
            { "es", new Dictionary<string, string> {
                {"nav_dash", "Panel"}, {"nav_custom", "Ajuste"}, {"nav_light", "Luces"}, {"nav_apps", "Reglas App"},
                {"nav_settings", "Ajustes"}, {"nav_about", "Acerca de"},
                {"auto_sync", "Sincronizar con Botón Modo"},
                {"card_tel", "TELEMETRÍA DEL SISTEMA"}, {"card_ctrl", "PERFILES Y ACCIONES"}, {"card_log", "REGISTRO"},
                {"lbl_pwr", "Energía:"}, {"lbl_bat", "Batería / Salud:"}, {"lbl_mode", "Modo PredatorSense:"},
                {"lbl_ov", "Modo Energía:"}, {"lbl_temp", "Temp. Sistema / CPU:"}, {"lbl_boost", "Turbo CPU:"},
                {"lbl_freq", "Frec. Máx (P / E):"}, {"lbl_sched", "Planificador:"}, {"lbl_gpu", "Estado / Temp dGPU:"},
                {"lbl_nvapi", "Procesos NVAPI:"}, {"lbl_sess", "Resumen Sesión:"},
                {"btn_eco", "Eco Frío"}, {"btn_daily", "Diario"}, {"btn_game", "Juego Frío"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Defecto"}, {"btn_widget", "Mini Widget"}, {"btn_save_apply", "Guardar y Aplicar"},
                {"btn_save", "Guardar"}, {"btn_clear_log", "Limpiar"}
            }},
            { "fr", new Dictionary<string, string> {
                {"nav_dash", "Tableau"}, {"nav_custom", "Réglages"}, {"nav_light", "Éclairage"}, {"nav_apps", "Règles App"},
                {"nav_settings", "Paramètres"}, {"nav_about", "À propos"},
                {"auto_sync", "Sync Bouton Mode"},
                {"card_tel", "TÉLÉMÉTRIE SYSTÈME"}, {"card_ctrl", "PROFILS ET ACTIONS"}, {"card_log", "JOURNAL"},
                {"lbl_pwr", "Alimentation :"}, {"lbl_bat", "Batterie / Santé :"}, {"lbl_mode", "Mode PredatorSense :"},
                {"lbl_ov", "Mode d'énergie :"}, {"lbl_temp", "Temp. Système / CPU :"}, {"lbl_boost", "Turbo CPU :"},
                {"lbl_freq", "Fréq. Max (P / E) :"}, {"lbl_sched", "Ordonnanceur :"}, {"lbl_gpu", "État / Temp dGPU :"},
                {"lbl_nvapi", "Processus NVAPI :"}, {"lbl_sess", "Résumé Session :"},
                {"btn_eco", "Éco Froid"}, {"btn_daily", "Quotidien"}, {"btn_game", "Jeu Froid"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Défaut"}, {"btn_widget", "Mini Widget"}, {"btn_save_apply", "Enregistrer"},
                {"btn_save", "Enregistrer"}, {"btn_clear_log", "Effacer"}
            }},
            { "de", new Dictionary<string, string> {
                {"nav_dash", "Übersicht"}, {"nav_custom", "Tuning"}, {"nav_light", "Licht"}, {"nav_apps", "App-Regeln"},
                {"nav_settings", "Einstellungen"}, {"nav_about", "Über"},
                {"auto_sync", "Auto-Sync mit Mode-Taste"},
                {"card_tel", "SYSTEM-TELEMETRIE"}, {"card_ctrl", "PROFILE & AKTIONEN"}, {"card_log", "PROTOKOLL"},
                {"lbl_pwr", "Stromquelle:"}, {"lbl_bat", "Akku / Zustand:"}, {"lbl_mode", "PredatorSense-Modus:"},
                {"lbl_ov", "Energiemodus:"}, {"lbl_temp", "System / CPU-Temp:"}, {"lbl_boost", "CPU-Boost:"},
                {"lbl_freq", "Max Takt (P / E):"}, {"lbl_sched", "Thread-Planung:"}, {"lbl_gpu", "dGPU Status / Temp:"},
                {"lbl_nvapi", "NVAPI-Prozesse:"}, {"lbl_sess", "Sitzungsstatistik:"},
                {"btn_eco", "Cold Eco"}, {"btn_daily", "Alltag"}, {"btn_game", "Cool Gaming"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Standard"}, {"btn_widget", "Mini-Widget"}, {"btn_save_apply", "Speichern & Anwenden"},
                {"btn_save", "Speichern"}, {"btn_clear_log", "Leeren"}
            }},
            { "pt", new Dictionary<string, string> {
                {"nav_dash", "Painel"}, {"nav_custom", "Ajuste"}, {"nav_light", "Luzes"}, {"nav_apps", "Regras App"},
                {"nav_settings", "Configurações"}, {"nav_about", "Sobre"},
                {"auto_sync", "Sincronizar Botão Modo"},
                {"card_tel", "TELEMETRIA DO SISTEMA"}, {"card_ctrl", "PERFIS E AÇÕES"}, {"card_log", "REGISTRO"},
                {"lbl_pwr", "Energia:"}, {"lbl_bat", "Bateria / Saúde:"}, {"lbl_mode", "Modo PredatorSense:"},
                {"lbl_ov", "Modo Energia:"}, {"lbl_temp", "Temp. Sistema / CPU:"}, {"lbl_boost", "Turbo CPU:"},
                {"lbl_freq", "Freq. Máx (P / E):"}, {"lbl_sched", "Escalonamento:"}, {"lbl_gpu", "Estado / Temp dGPU:"},
                {"lbl_nvapi", "Processos NVAPI:"}, {"lbl_sess", "Resumo Sessão:"},
                {"btn_eco", "Eco Frio"}, {"btn_daily", "Diário"}, {"btn_game", "Jogo Frio"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Padrão"}, {"btn_widget", "Mini Widget"}, {"btn_save_apply", "Salvar e Aplicar"},
                {"btn_save", "Salvar"}, {"btn_clear_log", "Limpar"}
            }},
            { "pl", new Dictionary<string, string> {
                {"nav_dash", "Panel"}, {"nav_custom", "Strojenie"}, {"nav_light", "Podświetlenie"}, {"nav_apps", "Reguły App"},
                {"nav_settings", "Ustawienia"}, {"nav_about", "O programie"},
                {"auto_sync", "Auto-Sync z przyciskiem Mode"},
                {"card_tel", "TELEMETRIA SYSTEMU"}, {"card_ctrl", "PROFILE I AKCJE"}, {"card_log", "DZIENNIK"},
                {"lbl_pwr", "Zasilanie:"}, {"lbl_bat", "Bateria / Stan:"}, {"lbl_mode", "Tryb PredatorSense:"},
                {"lbl_ov", "Tryb zasilania:"}, {"lbl_temp", "Temp. System / CPU:"}, {"lbl_boost", "Turbo CPU:"},
                {"lbl_freq", "Maks. Takt (P / E):"}, {"lbl_sched", "Planowanie:"}, {"lbl_gpu", "Stan / Temp dGPU:"},
                {"lbl_nvapi", "Procesy NVAPI:"}, {"lbl_sess", "Podsumowanie:"},
                {"btn_eco", "Cold Eco"}, {"btn_daily", "Codzienny"}, {"btn_game", "Chłodna Gra"}, {"btn_turbo", "Turbo"},
                {"btn_def", "Domyślne"}, {"btn_widget", "Mini Widżet"}, {"btn_save_apply", "Zapisz i Zastosuj"},
                {"btn_save", "Zapisz"}, {"btn_clear_log", "Wyczyść"}
            }},
            { "ja", new Dictionary<string, string> {
                {"nav_dash", "ダッシュボード"}, {"nav_custom", "カスタム調整"}, {"nav_light", "ライティング"}, {"nav_apps", "アプリ連携"},
                {"nav_settings", "設定"}, {"nav_about", "情報"},
                {"auto_sync", "モードボタン自動同期"},
                {"card_tel", "システム情報"}, {"card_ctrl", "プロファイル切替"}, {"card_log", "ログ"},
                {"lbl_pwr", "電源:"}, {"lbl_bat", "バッテリー / 健康状態:"}, {"lbl_mode", "PredatorSense モード:"},
                {"lbl_ov", "電源モード:"}, {"lbl_temp", "システム / CPU 温度:"}, {"lbl_boost", "CPU ブースト:"},
                {"lbl_freq", "最大周波数 (P / E):"}, {"lbl_sched", "スレッド制御:"}, {"lbl_gpu", "dGPU 状態 / 温度:"},
                {"lbl_nvapi", "NVAPI プロセス:"}, {"lbl_sess", "セッション統計:"},
                {"btn_eco", "Cold Eco"}, {"btn_daily", "通常"}, {"btn_game", "ゲーム"}, {"btn_turbo", "ターボ"},
                {"btn_def", "初期化"}, {"btn_widget", "ミニ表示"}, {"btn_save_apply", "保存して適用"},
                {"btn_save", "設定保存"}, {"btn_clear_log", "ログ消去"}
            }},
            { "zh", new Dictionary<string, string> {
                {"nav_dash", "仪表盘"}, {"nav_custom", "自定义调节"}, {"nav_light", "灯效"}, {"nav_apps", "应用规则"},
                {"nav_settings", "设置"}, {"nav_about", "关于"},
                {"auto_sync", "与模式按键自动同步"},
                {"card_tel", "实时系统遥测"}, {"card_ctrl", "模式切换与操作"}, {"card_log", "活动日志"},
                {"lbl_pwr", "电源状态:"}, {"lbl_bat", "电池功率 / 健康:"}, {"lbl_mode", "PredatorSense 模式:"},
                {"lbl_ov", "电源模式:"}, {"lbl_temp", "系统 / CPU 温度:"}, {"lbl_boost", "CPU 睿频:"},
                {"lbl_freq", "最高频率 (P / E):"}, {"lbl_sched", "线程调度:"}, {"lbl_gpu", "独显状态 / 温度:"},
                {"lbl_nvapi", "NVAPI 进程:"}, {"lbl_sess", "会话统计:"},
                {"btn_eco", "冰冷节能"}, {"btn_daily", "均衡日常"}, {"btn_game", "冷静游戏"}, {"btn_turbo", "狂暴"},
                {"btn_def", "恢复默认"}, {"btn_widget", "迷你悬浮窗"}, {"btn_save_apply", "保存并应用"},
                {"btn_save", "保存设置"}, {"btn_clear_log", "清空日志"}
            }}
        };
    }
}
