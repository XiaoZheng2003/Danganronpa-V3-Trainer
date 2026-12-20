using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace V3Studio
{
    internal static class Locale
    {
        internal static readonly string[] Display={"简体中文","繁體中文","English","日本語"};
        internal static readonly string[] Cultures={"zh-CN","zh-TW","en-US","ja-JP"};
        private static readonly Dictionary<string,string[]> Phrases=Read("Text");
        private static readonly Dictionary<string,string[]> Names=Read("Names");
        internal static int Index {get;private set;}
        private static string Preference=>Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData),"V3Studio","language.txt");
        private static Dictionary<string,string[]> Read(string source)
        {
            var map=new Dictionary<string,string[]>(StringComparer.Ordinal);
            using(var stream=typeof(Locale).Assembly.GetManifestResourceStream("V3Studio."+source))
            using(var reader=new StreamReader(stream,new UTF8Encoding(false,true)))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    if(line.Length==0)continue;
                    var v=line.Replace("\\s"," ").Replace("\\n","\n").Replace("\\r","\r").Split('\t');
                    if(v.Length!=4 || Array.Exists(v,x=>string.IsNullOrEmpty(x)))throw new InvalidDataException(source);
                    map.Add(v[0],v);
                }
            }
            return map;
        }
        internal static void Initialize()
        {
            string system=CultureInfo.CurrentUICulture.Name;
            int index=system.StartsWith("ja")?3:system.StartsWith("zh")?
                (system.EndsWith("TW") || system.EndsWith("HK") || system.EndsWith("MO") || system.EndsWith("Hant")?1:0):2;
#if !TESTS
            try
            {
                if(File.Exists(Preference))
                {
                    int found=Array.IndexOf(Cultures,File.ReadAllText(Preference).Trim());
                    if(found>=0)index=found;
                }
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
#endif
            Select(index,false);
        }
        internal static void Select(int index,bool remember)
        {
            if(index<0 || index>=Cultures.Length)throw new ArgumentOutOfRangeException(nameof(index));
#if !TESTS
            if(remember)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Preference));
                File.WriteAllText(Preference,Cultures[index],new UTF8Encoding(false));
            }
#endif
            Index=index;
            var culture=CultureInfo.GetCultureInfo(Cultures[index]);
            Thread.CurrentThread.CurrentUICulture=culture;Thread.CurrentThread.CurrentCulture=culture;
        }
        internal static string T(string key)=>Index==0 || key==null || !Phrases.TryGetValue(key,out var v)?key:v[Index];
        internal static string Name(string type,int id,string fallback)
            =>Index!=0 && Names.TryGetValue(type+"/"+id.ToString(CultureInfo.InvariantCulture),out var v)?v[Index]:fallback;
#if TESTS
        internal static int TextCount=>Phrases.Count;
        internal static int NameCount=>Names.Count;
#endif
    }
}
