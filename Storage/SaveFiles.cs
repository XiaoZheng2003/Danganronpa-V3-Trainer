using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace V3Studio
{
    internal sealed class SlotFile
    {
        internal string File, Chapter, PlayTime, Slot, Profile, Issue;
        internal DateTime Modified, Saved;
        internal int Count,Level;
        internal bool Ready;
        public override string ToString() => (Slot.Length==2 ? Locale.T("槽位 ")+Slot : Slot) +
            "   ·   " + (Issue != null ? Locale.T("格式异常") : Ready ? Count+Locale.T(" 名已育成") :
                Level>0 ? Locale.T("本篇")+" Lv."+Level : Locale.T("暂无育成记录")) +
            "   ·   " + (Saved==default(DateTime)?Modified:Saved).ToString("yyyy-MM-dd HH:mm:ss") + (string.IsNullOrEmpty(Profile)?"":"   ·   "+Profile);
        internal static SlotFile Read(string path)
        {
            string full=Path.GetFullPath(path);
            var m=Regex.Match(Path.GetFileName(full),@"^SAVE-DATA(\d\d)\.dat$", RegexOptions.IgnoreCase);
            var dir=new DirectoryInfo(Path.GetDirectoryName(full));
            string profile=dir.Parent?.Name=="567640"?dir.Parent.Parent?.Name:"";
            var slot=new SlotFile { File=full, Slot=m.Success?m.Groups[1].Value:Path.GetFileName(full),
                Modified=System.IO.File.GetLastWriteTime(full), Profile=profile };
            try
            {
                var d=SaveFiles.Open(full);
                slot.Ready=d.Ready; slot.Count=d.Graduates().Count();
                if(d.HasStory)slot.Level=d.H(GameData.StoryLevel);
                try
                {
                    var b=d.Data;
                    slot.Saved=new DateTime(b[0x580]+1900,b[0x581],b[0x582],b[0x583],b[0x584],b[0x585]);
                }
                catch(ArgumentOutOfRangeException){slot.Saved=slot.Modified;}
                slot.Chapter=Regex.Replace(d.TextAt(128,128).Normalize(NormalizationForm.FormKC),@"\s+"," ").Trim();
                slot.PlayTime=Regex.Match(d.TextAt(256,1024),@"\d{1,6}:\d{2}:\d{2}").Value;
            }
            catch(Exception ex) { slot.Issue=ex.Message; }
            return slot;
        }
    }
    internal sealed class Backup
    {
        internal string Path;
        internal DateTime Time;
        internal string Description;
        public override string ToString() => Time.ToString("yyyy-MM-dd HH:mm:ss")+"   ·   "+Description;
    }

    internal static class SaveFiles
    {
        internal static string BackupHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"V3Studio","Backups");
        internal static bool Running()
        {
            var games=Process.GetProcessesByName("Dangan3Win");
            foreach(var p in games)p.Dispose();
            return games.Length!=0;
        }
        internal static IEnumerable<SlotFile> Discover()
        {
            var roots=new List<string>();
            try
            {
                roots.Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string);
                roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath",null) as string);
            }
            catch(Exception) { }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string root in roots.Where(x=>!string.IsNullOrWhiteSpace(x)))
            {
                try
                {
                    string user=Path.Combine(root,"userdata");
                    if(!Directory.Exists(user))continue;
                    foreach(var account in Directory.EnumerateDirectories(user))
                    {
                        string folder=Path.Combine(account,"567640","remote");
                        if(!Directory.Exists(folder))continue;
                        foreach(var path in Directory.EnumerateFiles(folder,"SAVE-DATA*.dat"))
                            if(Regex.IsMatch(Path.GetFileName(path),@"^SAVE-DATA\d\d\.dat$",RegexOptions.IgnoreCase))
                                paths.Add(Path.GetFullPath(path));
                    }
                }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
            return paths.Select(SlotFile.Read).OrderByDescending(x=>x.Ready || x.Level>0).ThenByDescending(x=>x.Modified).ToList();
        }

        internal static GameData Open(string path)
        {
            GameData.Check(!Path.GetFileName(path).ToUpperInvariant().Contains("DEMO"),Locale.T("不支持体验版存档。"));
            GameData.Check(new FileInfo(path).Length==GameData.FileSize,Locale.T("文件长度不符，请选择原版 Steam 存档。"));
            return GameData.Load(File.ReadAllBytes(path));
        }
        internal static string Hash(byte[] data)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        internal static string BackupDir(string path)
        {
            string id=Hash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())).Substring(0,16);
            return Path.Combine(BackupHome,Path.GetFileNameWithoutExtension(path)+"-"+id);
        }
        internal static IEnumerable<Backup> ListBackups(string path)
        {
            string dir=BackupDir(path);
            if(!Directory.Exists(dir))yield break;
            foreach(string p in Directory.EnumerateFiles(dir,"*.bak").OrderByDescending(x=>x))
            {
                var name=Path.GetFileNameWithoutExtension(p).Split('_');
                if(name.Length!=4 || name[3].Length!=64)continue;
                yield return new Backup { Path=p, Time=File.GetLastWriteTime(p), Description=
                    name[1]=="auto"?Locale.T("写入前自动备份"):name[1]=="restore"?Locale.T("恢复前自动备份"):name[1]=="live"?Locale.T("连接游戏前备份"):Locale.T("手动备份") };
            }
        }
        internal static string MakeBackup(string path,byte[] data,string reason)
        {
            string dir=BackupDir(path);
            Directory.CreateDirectory(dir);
            string dest=Path.Combine(dir,DateTime.Now.ToString("yyyyMMdd-HHmmssfff",CultureInfo.InvariantCulture)+"_"+reason+"_"+Guid.NewGuid().ToString("N").Substring(0,8)+"_"+Hash(data)+".bak");
            CreateVerified(dest,data);
            return dest;
        }
        internal static byte[] ReadBackup(string target,string backup)
        {
            GameData.Check(string.Equals(Path.GetFullPath(Path.GetDirectoryName(backup)),Path.GetFullPath(BackupDir(target)),StringComparison.OrdinalIgnoreCase),
                Locale.T("所选备份不属于当前槽位。"));
            var data=Open(backup).Data;
            GameData.Check(Path.GetFileName(backup).EndsWith("_"+Hash(data)+".bak",StringComparison.OrdinalIgnoreCase),
                Locale.T("备份校验失败，文件可能已被其他程序修改。"));
            return data;
        }
        private static void CreateVerified(string path,byte[] data)
        {
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                output.Write(data,0,data.Length); output.Flush(true);
            }
            GameData.Check(Changes.Equal(data,File.ReadAllBytes(path)),Locale.T("写入后的文件校验失败。"));
        }
        internal static void Export(string path,GameData edited)
        {
            GameData.Check(!edited.Live,Locale.T("内存快照不是完整存档。"));
            GameData.Load(edited.Data);
            GameData.Check(!File.Exists(path),Locale.T("导出文件已存在，请使用新文件名。"));
            GameData.Check(string.Equals(Path.GetExtension(path),".dat",StringComparison.OrdinalIgnoreCase),Locale.T("请用 .dat 文件名。"));
            if(Regex.IsMatch(Path.GetFullPath(path),@"[\\/]567640[\\/]remote[\\/]",RegexOptions.IgnoreCase))
                throw new IOException(Locale.T("请将副本导出到 Steam 云存档目录以外的文件夹。"));
            CreateVerified(path,edited.Data);
        }
        internal static string Write(string path,GameData before,GameData edited)
        {
            GameData.Check(!edited.Live && !before.Live,Locale.T("实时模式不能写入文件。"));
            GameData.Load(edited.Data);
            GameData.Check(Changes.Fields(before,edited).Count!=0,Locale.T("没有需要写入的改动。"));
            return Replace(path,before.Data,edited.Data,"auto");
        }
        internal static byte[] ReadCurrentForRecovery(string path)
        {
            CheckRecoverySize(path);
            return File.ReadAllBytes(path);
        }
        private static void CheckRecoverySize(string path)
        {
            GameData.Check(new FileInfo(path).Length<=GameData.FileSize*4,Locale.T("当前文件大小异常，已拦截恢复。可以在备份目录中查看原存档。"));
        }
        internal static string Restore(string path, byte[] expected, string backup)
        {
            CheckRecoverySize(path);
            return Replace(path,expected,ReadBackup(path,backup),"restore");
        }
        private static string Replace(string path,byte[] expected,byte[] replacement,string reason)
        {
            path=Path.GetFullPath(path);
            GameData.Check(!Running(),Locale.T("请先退出游戏，等 Steam 云同步完成后再写入或恢复。"));
            GameData.Check((File.GetAttributes(path)&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))==0,Locale.T("目标为只读或链接文件，已停止写入。"));
            GameData.Check(Path.GetExtension(path).Equals(".dat",StringComparison.OrdinalIgnoreCase),Locale.T("原文件写入只支持 .dat。"));
            GameData.Check(Changes.Equal(File.ReadAllBytes(path),expected),Locale.T("源文件已经变化，请重新读取后再试。"));
            GameData.Check(!Changes.Equal(replacement,expected),Locale.T("所选内容与当前文件完全相同。"));
            string bak;
            bool damaged=false;
            if(reason=="restore")
            {
                try{GameData.Load(expected);}catch(Exception){damaged=true;}
            }
            if(damaged)
            {
                var folder=BackupDir(path);
                Directory.CreateDirectory(folder);
                bak=Path.Combine(folder,"before-recovery-"+Guid.NewGuid().ToString("N")+".damaged");
                CreateVerified(bak,expected);
            }
            else bak=MakeBackup(path,expected,reason);
            string tmp=Path.Combine(Path.GetDirectoryName(path),".v3-"+Guid.NewGuid().ToString("N")+".tmp");
            string displaced=tmp+".previous";
            try
            {
                CreateVerified(tmp,replacement);
                GameData.Check(!Running() && Changes.Equal(File.ReadAllBytes(path),expected),Locale.T("游戏已启动或文件被更新，已取消写入。"));
                File.Replace(tmp,path,displaced);
                byte[] old=File.ReadAllBytes(displaced);
                if(!Changes.Equal(old,expected))
                {
                    if(Changes.Equal(File.ReadAllBytes(path),replacement))File.Replace(displaced,path,null);
                    throw new IOException(Locale.T("文件在替换时发生变化，请检查存档目录与备份。"));
                }
                if(!Changes.Equal(File.ReadAllBytes(path),replacement))
                    throw new IOException(Locale.T("替换后校验失败。原始文件已保存至 ")+bak);
                File.Delete(displaced);
                return bak;
            }
            finally
            {
                try{if(File.Exists(tmp)) File.Delete(tmp);}catch(IOException){}
            }
        }
    }
}