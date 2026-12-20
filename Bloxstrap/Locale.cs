using System.Windows;

namespace Bloxstrap
{
    internal static class Locale
    {
        public static CultureInfo CurrentCulture { get; private set; } = CultureInfo.InvariantCulture;

        public static bool RightToLeft { get; private set; } = false;

        /// <summary>
        /// 系统本身的界面语言。必须在任何人调用 Set 之前记下来 ——
        /// 之前 Set("nil") 直接读 Thread.CurrentUICulture，用户先选德语再切回「跟随系统」，
        /// 读到的还是德语，语言就切不回去了
        /// </summary>
        private static CultureInfo _systemCulture = CultureInfo.CurrentUICulture;

        private static readonly List<string> _rtlLocales = new() { "ar", "he", "fa" };

        public static readonly Dictionary<string, string> SupportedLocales = new()
        {
            { "nil", Strings.Common_SystemDefault },
            { "en", "English" },
            { "en-US", "English (United States)" },
#if QA_BUILD
            { "sq", "Albanian" }, // Albanian (TODO: translate string)
#endif
            { "ar", "العربية" }, // Arabic
            { "bg", "Български" }, // Bulgarian
#if QA_BUILD
            { "bn", "বাংলা" }, // Bengali
#endif
            { "bs", "Bosanski" }, // Bosnian
            { "cs", "Čeština" }, // Czech
            { "de", "Deutsch" }, // German
            { "da", "Dansk" }, // Danish
            { "es-ES", "Español" }, // Spanish
#if QA_BUILD
            { "el", "Ελληνικά" }, // Greek
#endif
            { "fa", "فارسی" }, // Persian
            { "fi", "Suomi" }, // Finnish
            { "fil", "Filipino" }, // Filipino
            { "fr", "Français" }, // French
#if QA_BUILD
            { "he", "עברית‎" }, // Hebrew
            { "hi", "Hindi (Latin)" }, // Hindi
#endif
            { "hr", "Hrvatski" }, // Croatian
            { "hu", "Magyar" }, // Hungarian
#if QA_BUILD
            { "is", "Íslenska" }, // Icelandic
#endif
            { "id", "Bahasa Indonesia" }, // Indonesian
            { "it", "Italiano" }, // Italian
            { "ja", "日本語" }, // Japanese
            { "ko", "한국어" }, // Korean
            { "lv", "Latviešu" }, // Latvian
            { "lt", "Lietuvių" }, // Lithuanian
            { "ms", "Malay" }, // Malay
            { "nl", "Nederlands" }, // Dutch
#if QA_BUILD
            { "et", "Eesti Keel" }, // Estonian
            { "no", "Bokmål" }, // Norwegian
#endif
            { "pl", "Polski" }, // Polish
#if QA_BUILD
            { "pt-PT", "Portugese (European)" }, // Portuguese (TODO: translate)
#endif
            { "pt-BR", "Português (Brasil)" }, // Portuguese, Brazilian
            { "ro", "Română" }, // Romanian
            { "ru", "Русский" }, // Russian
#if QA_BUILD
            { "sr-CS", "Serbian (Latin)" }, // Serbian (TODO: translate)
#endif
            { "sv-SE", "Svenska" }, // Swedish
            { "th", "ภาษาไทย" }, // Thai
            { "tr", "Türkçe" }, // Turkish
            { "uk", "Українська" }, // Ukrainian
            { "vi", "Tiếng Việt" }, // Vietnamese
            { "zh-CN", "中文 (简体)" }, // Chinese Simplified
            { "zh-HK", "中文 (香港)" }, // Chinese Traditional, Hong Kong
            { "zh-TW", "中文 (繁體)" } // Chinese Traditional
        };

        public static string GetIdentifierFromName(string language) => SupportedLocales.FirstOrDefault(x => x.Value == language).Key ?? "nil";

        public static List<string> GetLanguages()
        {
            var languages = new List<string>();
            
            languages.AddRange(SupportedLocales.Values.Take(3));
            languages.AddRange(SupportedLocales.Values.Where(x => !languages.Contains(x)).OrderBy(x => x));
            languages[0] = Strings.Common_SystemDefault; // set again for any locale changes

            return languages;
        }

        public static void Set(string identifier)
        {
            if (!SupportedLocales.ContainsKey(identifier))
                identifier = "nil";

            if (identifier == "nil")
            {
                CurrentCulture = _systemCulture;

                // 之前切到具体语言时改过这两个全局值，切回系统默认要一起还原，
                // 否则资源查找还是按旧语言来，界面不会变
                CultureInfo.DefaultThreadCurrentUICulture = _systemCulture;
                Thread.CurrentThread.CurrentUICulture = _systemCulture;
            }
            else
            {
                CurrentCulture = new CultureInfo(identifier);

                CultureInfo.DefaultThreadCurrentUICulture = CurrentCulture;
                Thread.CurrentThread.CurrentUICulture = CurrentCulture;
            }

            RightToLeft = _rtlLocales.Any(CurrentCulture.Name.StartsWith);
        }

        public static void Initialize()
        {
            // 先把系统语言钉住，后面 Set("nil") 切回来都靠它
            _systemCulture = CultureInfo.CurrentUICulture;

            Set("nil");

            // https://supportcenter.devexpress.com/ticket/details/t905790/is-there-a-way-to-set-right-to-left-mode-in-wpf-for-the-whole-application
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
            {
                var window = (Window)sender;

                if (RightToLeft)
                {
                    window.FlowDirection = FlowDirection.RightToLeft;

                    if (window.ContextMenu is not null)
                        window.ContextMenu.FlowDirection = FlowDirection.RightToLeft;
                }
                else if (CurrentCulture.Name.StartsWith("th"))
                {
                    window.FontFamily = new System.Windows.Media.FontFamily(new Uri("pack://application:,,,/Resources/Fonts/"), "./#Noto Sans Thai");
                }

#if QA_BUILD
                window.BorderBrush = System.Windows.Media.Brushes.Red;
                window.BorderThickness = new Thickness(4);
#endif
            }));
        }
    }
}
