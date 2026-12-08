// Player-facing text: a tiny two-language table (English default + Turkish). Why a table in code and not Unity Localization:
// one mission and ~25 strings; the package adds an addressables build step and a settings asset the code-built project
// (CiBuild) does not carry. When the string count grows this moves to a data file with the same keys.
// Language comes from the device (Application.systemLanguage); anything other than Turkish falls back to English, and a key
// missing from a language falls back to English too, so a half-translated table never shows an empty label.
using System.Collections.Generic;
using UnityEngine;

namespace KeplerDrift.Game
{
    public static class Strings
    {
        public enum Lang { En, Tr }

        public static Lang Current = Application.systemLanguage == SystemLanguage.Turkish ? Lang.Tr : Lang.En;

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "mission.mars", "MISSION 3 · MARS" },
            { "shield", "SHIELD" },
            { "speed", "SPEED" },
            { "fuel", "FUEL" },
            { "heat", "HEAT" },
            { "sample", "SAMPLE" },
            { "landing", "DOCK" },
            { "hint", "Hold · release · tap while flying = fuel" },
            { "perfect", "PERFECT" },
            { "hit", "IMPACT" },
            { "too_fast", "TOO FAST" },
            { "soft_landing", "SOFT LANDING" },
            { "relay_lit", "RELAY ONLINE" },
            { "gate_open", "GATE OPEN" },
            { "gate_closed", "GATE CLOSED" },
            { "wrong_way", "WRONG WAY" },
            { "mission.relay", "MISSION 4 · RELAY" },
            { "mission.kick", "MISSION 5 · KICK" },
            { "slingshot", "SLINGSHOT" },
            { "stage_armed", "KICK STAGE READY · TAP" },
            { "stage_fire", "KICK" },
            { "shatter", "BREAK" },
            { "shield_up", "SHIELD +1 · MAGNETOSPHERE" },
            { "decode_pad", "Answer the signal · tap = short · hold = long" },
            { "decoded", "DECODED" },
            { "story.relay.decoded", "> Pattern locked. Bearing: Jupiter.\n> Someone wants to be found." },
            { "story.kick.before", "> Debris wall ahead. Arrive fast or bring a kick stage." },
            { "gate", "GATE" },
            { "relays", "RELAYS" },
            { "next_mission", "NEXT MISSION" },
            { "signal", "SIGNAL" },
            { "story.mars.before", "> Transfer window open. Mars, go." },
            { "story.relay.before", "> Relays A and B dark. Light both to open the gate." },
            { "story.relay.after", "> Relays online. Listening...\n> Pulse detected beyond Mars.\n> 3 short, 1 long. Not natural." },
            { "mission_complete", "MISSION COMPLETE" },
            { "signal_lost", "SIGNAL LOST" },
            { "retry", "Retry" },
            { "sound", "SOUND" },
            { "sound_off", "SOUND\nOFF" },
            { "star_dock", "DOCK" },
            { "star_samples", "SAMPLE 3/3" },
            { "star_fuel", "FUEL ≥ 2" },
        };

        static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {
            { "mission.mars", "GÖREV 3 · MARS" },
            { "shield", "KALKAN" },
            { "speed", "HIZ" },
            { "fuel", "YAKIT" },
            { "heat", "ISI" },
            { "sample", "ÖRNEK" },
            { "landing", "İNİŞ" },
            { "hint", "Basılı tut · bırak · uçarken dokun = yakıt" },
            { "perfect", "KUSURSUZ" },
            { "hit", "ÇARPIŞMA" },
            { "too_fast", "ÇOK HIZLI" },
            { "soft_landing", "YUMUŞAK İNİŞ" },
            { "relay_lit", "RÖLE AÇIK" },
            { "gate_open", "KAPI AÇIK" },
            { "gate_closed", "KAPI KAPALI" },
            { "wrong_way", "TERS YÖN" },
            { "mission.relay", "GÖREV 4 · RÖLE" },
            { "mission.kick", "GÖREV 5 · İTKİ" },
            { "slingshot", "SAPAN" },
            { "stage_armed", "İTKİ KADEMESİ HAZIR · DOKUN" },
            { "stage_fire", "İTKİ" },
            { "shatter", "KIRILDI" },
            { "shield_up", "KALKAN +1 · MANYETOSFER" },
            { "decode_pad", "Sinyale cevap ver · dokun = kısa · basılı tut = uzun" },
            { "decoded", "ÇÖZÜLDÜ" },
            { "story.relay.decoded", "> Desen kilitlendi. Yön: Jüpiter.\n> Biri bulunmak istiyor." },
            { "story.kick.before", "> Önde enkaz duvarı. Hızlı gel ya da itki kademesi al." },
            { "gate", "KAPI" },
            { "relays", "RÖLE" },
            { "next_mission", "SONRAKİ GÖREV" },
            { "signal", "SİNYAL" },
            { "story.mars.before", "> Transfer penceresi açık. Mars, devam." },
            { "story.relay.before", "> Röle A ve B karanlık. Kapıyı açmak için ikisini de yak." },
            { "story.relay.after", "> Röleler açık. Dinleniyor...\n> Mars ötesinden bir darbe.\n> 3 kısa, 1 uzun. Doğal değil." },
            { "mission_complete", "GÖREV TAMAM" },
            { "signal_lost", "SİNYAL KAYBI" },
            { "retry", "Yeniden" },
            { "sound", "SES" },
            { "sound_off", "SES\nKAPALI" },
            { "star_dock", "İNİŞ" },
            { "star_samples", "ÖRNEK 3/3" },
            { "star_fuel", "YAKIT ≥ 2" },
        };

        // fallback: used when the key is in neither table (e.g. a mission name not yet added); defaults to the key itself.
        public static string Get(string key, string fallback = null)
        {
            string s;
            if (Current == Lang.Tr && Tr.TryGetValue(key, out s)) return s;
            if (En.TryGetValue(key, out s)) return s;
            return fallback ?? key;
        }

        // Decimal separator follows the language (4.7 / 4,7): the readout is part of the localized UI.
        public static System.Globalization.CultureInfo Culture
        {
            get { return Current == Lang.Tr ? System.Globalization.CultureInfo.GetCultureInfo("tr-TR") : System.Globalization.CultureInfo.InvariantCulture; }
        }
    }
}
