using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace V3Studio
{
    internal sealed class DrawLog
    {
        // The journal stores numbers only, never a player name, Steam ID,
        // memory address, slot path or game bytes. Names are localized on read.
        private readonly string file;
        private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        internal readonly List<DrawBatch> Batches=new List<DrawBatch>();
        internal readonly HashSet<Guid> Current=new HashSet<Guid>();
        private readonly List<DrawBatch> unsaved=new List<DrawBatch>();
        internal int Skipped {get;private set;}
        internal string Warning {get;private set;}="";
        internal string Location=>file;
        private System.Threading.Mutex owner;
        private int ownerPid;
        // Only one Studio window can record a purchase for this game process.
        // The handle lifetime, not thread ownership, determines who records.
        internal bool Claim(int pid)
        {
            if(owner!=null && ownerPid==pid)return true;
            Release();
            var candidate=new System.Threading.Mutex(false,@"Local\V3Studio.DrawLog."+pid.ToString(Inv),out bool first);
            if(!first){candidate.Dispose();return false;}
            owner=candidate;ownerPid=pid;
            if(unsaved.Count==0)Load();
            return true;
        }
        internal void Release()
        {
            if(owner==null)return;
            Flush();owner.Dispose();owner=null;ownerPid=0;
        }
        internal DrawLog(string path=null)
        {
#if TESTS
            if(path==null)path=Path.Combine(Path.GetTempPath(),"V3Studio.Tests",Guid.NewGuid().ToString("N"),"pulls.tsv");
#endif
            file=path??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"V3Studio","pulls-v1.tsv");
            Load();
        }
        private static string Encode(DrawBatch b)
        {
            GameData.Check(b.Receipt,Locale.T("无法核对这一批抽卡记录。"));
            var values=new List<int>{b.Rpg?1:0,b.Tender,b.Cost,b.Remaining,b.Cards.Length};
            foreach(var c in b.Cards)values.AddRange(new[]{c.Id,c.Rank,c.Repeat?1:0});
            foreach(var item in b.Materials)values.AddRange(new[]{item.Key,item.Value});
            // Version 1 starts with the batch GUID. Keep those rows readable
            // without assigning rates based on the current machine.
            var r=b.Odds;
            string prefix=r==null?"":string.Join("\t",new[]{2,r.Level,r.N,r.S,r.U,r.Single,r.Ten}.Select(i=>i.ToString(Inv)))+"\t";
            return prefix+b.Id.ToString("N")+"\t"+b.When.Ticks.ToString(Inv)+"\t"+string.Join("\t",values.Select(i=>i.ToString(Inv)));
        }
        private static DrawBatch Decode(string text)
        {
            if(text.Length>1024)return null;
            var f=text.Split('\t');
            DrawOdds odds=null;
            if(f[0]=="2")
            {
                if(f.Length<17 || f.Length>64)return null;
                var rates=new int[6];
                for(int i=0;i<6;i++)if(!int.TryParse(f[i+1],NumberStyles.None,Inv,out rates[i]))return null;
                odds=DrawOdds.Create(rates[0],rates[1],rates[2],rates[3],rates[4],rates[5]);
                if(odds==null)return null;
                f=f.Skip(7).ToArray();
            }
            if(f.Length<10 || f.Length>57 || !Guid.TryParseExact(f[0],"N",out var id) ||
                !long.TryParse(f[1],NumberStyles.None,Inv,out var time) || time>DateTime.MaxValue.Ticks)return null;
            var v=new int[f.Length];
            for(int i=2;i<f.Length;i++)if(!int.TryParse(f[i],NumberStyles.None,Inv,out v[i]))return null;
            int count=v[6],end=7+3*count;
            if(v[2]>1 || (count!=1 && count!=10) || f.Length<end || (f.Length-end)%2!=0)return null;
            var b=new DrawBatch{Id=id,Odds=odds,When=new DateTime(time,DateTimeKind.Utc),Rpg=v[2]==1,Tender=v[3],Cost=v[4],
                Remaining=v[5],Cards=new Pull[count],Materials=new KeyValuePair<int,int>[(f.Length-end)/2]};
            for(int i=0;i<count;i++)
            {
                int a=7+i*3;if(v[a+2]>1)return null;
                b.Cards[i]=new Pull(v[a],v[a+1],v[a+2]==1);
            }
            for(int i=0;i<b.Materials.Length;i++)b.Materials[i]=new KeyValuePair<int,int>(v[end+i*2],v[end+i*2+1]);
            return b.Receipt?b:null;
        }
        private void Load()
        {
            var seen=new HashSet<Guid>();
            var loaded=new List<DrawBatch>();int skipped=0;
            try
            {
                if(File.Exists(file))foreach(string line in File.ReadLines(file,Encoding.UTF8))
                {
                    if(string.IsNullOrWhiteSpace(line))continue;
                    var b=Decode(line);
                    if(b==null || !seen.Add(b.Id)){skipped++;continue;}
                    loaded.Add(b);
                }
                Batches.Clear();Batches.AddRange(loaded);Current.IntersectWith(seen);Skipped=skipped;Warning="";
            }
            catch(Exception ex){Warning=Locale.T("无法读取本地记录。")+ex.Message;}
        }
        internal void Add(DrawBatch b)
        {
            if(b==null || !b.Receipt || !Current.Add(b.Id))return;
            Batches.Add(b);unsaved.Add(b);Flush();
        }
        internal void Flush()
        {
            if(unsaved.Count==0)return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var stream=new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read))
                {
                    if(stream.Length!=0)
                    {
                        stream.Position=stream.Length-1;
                        if(stream.ReadByte()!=10)stream.WriteByte(10);
                    }
                    foreach(var b in unsaved)
                    {
                        byte[] line=Encoding.UTF8.GetBytes(Encode(b)+"\n");
                        stream.Write(line,0,line.Length);
                    }
                    stream.Flush(true);
                }
                unsaved.Clear();Warning="";
            }
            catch(Exception ex){Warning=Locale.T("部分记录仅保留在内存中。")+ex.Message;}
        }
        internal void Clear()
        {
            if(File.Exists(file))
            {
                GameData.Check((File.GetAttributes(file)&FileAttributes.ReparsePoint)==0,Locale.T("记录文件为链接，已停止。"));
                File.Delete(file);
            }
            Batches.Clear();Current.Clear();unsaved.Clear();Warning="";Skipped=0;
        }
        internal static void Export(string path,IEnumerable<DrawBatch> batches,Func<Pull,bool> include)
        {
            GameData.Check(Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase),Locale.T("请选择 CSV 文件。"));
            using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var csv=new StreamWriter(stream,new UTF8Encoding(true)))
            {
                void Row(params string[] values)=>csv.WriteLine(string.Join(",",values.Select(x=>"\""+x.Replace("\"","\"\"")+"\"")));
                Row(Locale.T("时间"),Locale.T("批次"),Locale.T("入口"),Locale.T("方式"),Locale.T("序号"),Locale.T("角色"),Locale.T("稀有度"),Locale.T("结果"),Locale.T("支付方式"),Locale.T("本批花费"),Locale.T("剩余"),Locale.T("本批折算素材"),
                    Locale.T("抽卡机等级"),Locale.T("G 抽卡概率")+" N",Locale.T("G 抽卡概率")+" S",Locale.T("G 抽卡概率")+" U",Locale.T("用券保底"));
                foreach(var b in batches)
                {
                    bool first=true;
                    for(int i=0;i<b.Cards.Length;i++)
                    {
                        var c=b.Cards[i];if(!include(c))continue;
                        var r=b.Odds;
                        Row(b.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",Inv),b.Id.ToString("N"),b.Mode,b.Type,(i+1).ToString(Inv),
                            c.Name,c.Grade,c.Repeat?Locale.T("重复"):Locale.T("新卡"),b.Currency,first?b.Cost.ToString(Inv):"",first?b.Remaining.ToString(Inv):"",
                            first?string.Join(" / ",b.Materials.Select(x=>Catalog.ItemName(x.Key)+" × "+x.Value)):"",
                            r==null?"":r.Level.ToString(Inv),r==null?"":DrawOdds.Percent(r.N),r==null?"":DrawOdds.Percent(r.S),
                            r==null?"":DrawOdds.Percent(r.U),b.Tender==0?"":Catalog.Ranks[b.Tender]+" 100%");
                        first=false;
                    }
                }
            }
        }
    }
}
