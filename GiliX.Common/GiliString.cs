using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace GiliX.Common
{
    public static class GiliString
    {
        static GiliString()
        {
        }

        public static bool IsNullOrEmpty(this string? text)
        {
            return System.String.IsNullOrEmpty(text);
        }

        public static string UrlCorrection(this string text)
        {
            //HttpUtility.UrlDecode(encodedUrl)
            return Uri.UnescapeDataString(text);
        }

        public static string ToUtf8(this string input)
        {
            byte[] utf8Bytes = Encoding.UTF8.GetBytes(input);
            return Encoding.UTF8.GetString(utf8Bytes);
        }

        public static string Fix(this string text)
        {
            if (text is null)
            {
                return null;
            }

            text =
                text.Trim();

            if (text == string.Empty)
            {
                return null;
            }

            while (text.Contains("  "))
            {
                text =
                    text.Replace("  ", " ");
            }

            return text;
        }

        public static string PersianToEnglish(this string persianStr)
        {
            Dictionary<char, char> LettersDictionary = new Dictionary<char, char>
            {
                ['۰'] = '0',
                ['۱'] = '1',
                ['۲'] = '2',
                ['۳'] = '3',
                ['۴'] = '4',
                ['۵'] = '5',
                ['۶'] = '6',
                ['۷'] = '7',
                ['۸'] = '8',
                ['۹'] = '9'
            };
            foreach (var item in persianStr)
            {
                if (LettersDictionary.ContainsKey(item))
                {
                    persianStr = persianStr.Replace(item, LettersDictionary[item]);
                }
            }
            return persianStr;
        }
    }
}
