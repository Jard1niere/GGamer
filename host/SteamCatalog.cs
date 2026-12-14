using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace GGamer
{
    internal sealed class SteamEntry
    {
        public int AppId { get; set; }
        public string Title { get; set; }
        public string Original { get; set; }
        public string Developer { get; set; }
        public string[] Tags { get; set; }
        public bool Suggested { get { return Tags != null && Tags.Length > 0; } }
        public bool Installed { get; set; }
        public long PlayedSeconds { get; set; }
        public string LastPlayed { get; set; }
        public bool HasTime { get; set; }
        public bool Added { get; set; }
        internal string Root, Cover;
    }

    internal sealed class SteamCatalog
    {
        internal string Root, Account;
        internal Dictionary<int,SteamEntry> Items = new Dictionary<int,SteamEntry>();
        internal bool HasProfile;
        private static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);

        // Stable store tag IDs work across the Steam client's different UI languages.
        internal static string[] SuggestionTags(IEnumerable<int> tags)
        {
            var set = new HashSet<int>(tags);
            var result = new List<string>();
            if (set.Contains(3799)) result.Add("视觉小说");
            if (set.Contains(31275) || set.Contains(11014)) result.Add("文字冒险");
            return result.ToArray();
        }

        internal static string Locate(string configured)
        {
            foreach (string location in new[] { configured,
                Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string,
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath",null) as string,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam") })
            {
                if (!String.IsNullOrWhiteSpace(location) && Directory.Exists(Path.Combine(location,"steamapps")))
                    return Path.GetFullPath(location);
            }
            throw new IOException("未找到 Steam，请选择 Steam 安装目录。");
        }

        private static string ReadText(string file)
        {
            using (var stream = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream,Encoding.UTF8,true))
            {
                if (stream.Length > 32000000) throw new IOException("Steam 索引过大。");
                return reader.ReadToEnd();
            }
        }

        // A flat key path keeps similarly named fields in other Steam sections out of playtime.
        private static void Fields(string file, Action<string,string,string> visit)
        {
            string text = ReadText(file), key = null;
            var path = new Stack<string>();
            string section = "";
            for(int i=0; i<text.Length; )
            {
                char ch=text[i++];
                if (Char.IsWhiteSpace(ch)) continue;
                if (ch=='/' && i<text.Length && text[i]=='/') { while(i<text.Length && text[i]!='\n')i++; continue; }
                if (ch=='{')
                {
                    if (path.Count>64) throw new InvalidDataException("Steam 索引层级异常。");
                    path.Push(section);
                    section+="/"+(key??"").ToLowerInvariant();
                    key=null;
                    continue;
                }
                if (ch=='}') {if(path.Count>0)section=path.Pop();key=null;continue;}
                var token=new StringBuilder();
                if(ch=='"')
                {
                    while(i<text.Length)
                    {
                        ch=text[i++];
                        if(ch=='"')break;
                        if(ch=='\\' && i<text.Length && (text[i]=='\\'||text[i]=='"'))ch=text[i++];
                        token.Append(ch);
                    }
                }
                else
                {
                    token.Append(ch);
                    while(i<text.Length && !Char.IsWhiteSpace(text[i]) && text[i]!='{' && text[i]!='}')token.Append(text[i++]);
                }
                if(key==null)key=token.ToString();
                else {visit(section,key.ToLowerInvariant(),token.ToString());key=null;}
            }
        }

        internal static SteamCatalog Read(string root, string account=null, bool fast=false, bool needMetadata=false)
        {
            var result = new SteamCatalog {Root=Path.GetFullPath(root)};
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase){result.Root};
            string index=Path.Combine(root,"steamapps","libraryfolders.vdf");
            if(File.Exists(index))
                Fields(index,(section,key,value)=>{
                    if ((key=="path" || (section=="/libraryfolders" && Regex.IsMatch(key,@"^\d+$"))) &&
                        Regex.IsMatch(value,@"^[A-Za-z]:[\\/]"))folders.Add(value);
                });
            foreach (string folder in folders)
            {
                string apps=Path.Combine(folder,"steamapps");
                if(!Directory.Exists(apps))continue;
                string[] files;
                try { files=Directory.GetFiles(apps,"appmanifest_*.acf"); }
                catch(IOException){continue;} catch(UnauthorizedAccessException){continue;}
                foreach(string file in files)
                {
                    try
                    {
                        var values=new Dictionary<string,string>();
                        Fields(file,(section,key,value)=>{if(section=="/appstate")values[key]=value;});
                        int id;
                        string dir, title;
                        if(!values.ContainsKey("appid")||!Int32.TryParse(values["appid"],out id)||id<=0||id==228980||
                            !values.TryGetValue("installdir",out dir)||!values.TryGetValue("name",out title)||
                            String.IsNullOrWhiteSpace(dir)||dir=="."||dir==".."||dir.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                        string gameDir=Path.Combine(apps,"common",dir);
                        if(!Directory.Exists(gameDir))continue;
                        result.Items[id]=new SteamEntry{AppId=id,Title=title,Original=title,Root=gameDir,Installed=true};
                    }
                    catch(IOException){} catch(UnauthorizedAccessException){} catch(ArgumentException){}
                }
            }
            string users=Path.Combine(root,"userdata");
            if (Directory.Exists(users))
            {
                var configs=Directory.GetDirectories(users).Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^[1-9]\d{0,9}$"))
                    .Select(f=>new {Id=Path.GetFileName(f),Path=Path.Combine(f,"config","localconfig.vdf")})
                    .Where(f=>File.Exists(f.Path)).OrderByDescending(f=>File.GetLastWriteTimeUtc(f.Path)).ToList();
                string active=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0));
                if(String.IsNullOrEmpty(account))account=configs.Any(f=>f.Id==active)?active:configs.Select(f=>f.Id).FirstOrDefault();
                var profile=configs.FirstOrDefault(f=>f.Id==account);
                if(profile!=null)
                {
                    result.Account=account;
                    result.HasProfile=true;
                    Fields(profile.Path,(section,key,value)=>{
                        if(key!="playtime" && key!="lastplayed")return;
                        const string prefix="/userlocalconfigstore/software/valve/steam/apps/";
                        if(!section.StartsWith(prefix,StringComparison.Ordinal))return;
                        int id; long number;
                        if(!Int32.TryParse(section.Substring(prefix.Length),out id)||id<=0||id==228980||
                            !Int64.TryParse(value,out number)||number<0)return;
                        SteamEntry entry;
                        if(!result.Items.TryGetValue(id,out entry))result.Items[id]=entry=new SteamEntry{AppId=id};
                        if(key=="playtime" && number<=52596000){entry.HasTime=true;entry.PlayedSeconds=number*60;}
                        if(key=="lastplayed" && number>0 && number<4102444800L)entry.LastPlayed=Epoch.AddSeconds(number).ToString("o");
                    });
                }
            }
            if(fast&&!needMetadata)return result;
            try { result.Metadata(); }
            catch(IOException){} catch(UnauthorizedAccessException){} catch(ArgumentException){} catch(OverflowException){}
            if(fast)return result;
            foreach(var e in result.Items.Values.ToArray())
            {
                if(String.IsNullOrWhiteSpace(e.Title) || (!e.Installed && e.PlayedSeconds==0 && e.LastPlayed==null))
                { result.Items.Remove(e.AppId);continue; }
                if(e.Title.Length>140)e.Title=e.Title.Substring(0,140);
                if(!e.Installed)e.Root=Path.Combine(root,"steamapps","common",".ggamer-steam-"+e.AppId);
                e.Cover=CoverFile(root,e.AppId);
            }
            return result;
        }

        // Read the optional, indexed binary appinfo cache. Manifests still work if its format changes.
        private void Metadata()
        {
            string file=Path.Combine(Root,"appcache","appinfo.vdf");
            if(!File.Exists(file))return;
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new BinaryReader(stream))
            {
                if(stream.Length<32||reader.ReadUInt32()!=0x07564429)return;
                reader.ReadUInt32();
                long table=reader.ReadInt64();
                if(table<16||table>stream.Length-4)return;
                stream.Position=table;
                int count=reader.ReadInt32();
                if(count<1||count>500000)return;
                var keys=new string[count];
                for(int i=0;i<count;i++)keys[i]=CString(reader,stream.Length);
                stream.Position=16;
                while(stream.Position<table-8)
                {
                    int id=reader.ReadInt32();
                    long size=reader.ReadUInt32(), end=stream.Position+size;
                    if(id==0||end>table||size<60)break;
                    SteamEntry e;
                    if(Items.TryGetValue(id,out e))
                    {
                        stream.Position+=60;
                        var nodes=new Stack<string>();
                        string section="", type=null;
                        var storeTags = new HashSet<int>();
                        while(stream.Position<end)
                        {
                            byte tag=reader.ReadByte();
                            if(tag==8){if(nodes.Count==0)break;section=nodes.Pop();continue;}
                            int idx=reader.ReadInt32();
                            if(idx<0||idx>=keys.Length)break;
                            string key=keys[idx];
                            if(tag==0){if(nodes.Count>=32)break;nodes.Push(section);section+="/"+key;continue;}
                            if(tag==1)
                            {
                                string v=CString(reader,end);
                                int storeTag;
                                if(section=="/appinfo/common/store_tags" && Int32.TryParse(v,out storeTag))storeTags.Add(storeTag);
                                if(section=="/appinfo/common")
                                {
                                    if(key=="name"){e.Original=v;e.Title=v;}
                                    if(key=="type")type=v.ToLowerInvariant();
                                }
                                if(section=="/appinfo/common/name_localized" && key=="schinese" && v.Length>0)e.Title=v;
                                if(section=="/appinfo/extended" && key=="developer")e.Developer=v;
                            }
                            else if(tag==2 && section=="/appinfo/common/store_tags")storeTags.Add(reader.ReadInt32());
                            else if(tag==2||tag==3||tag==4||tag==6)stream.Position+=4;
                            else if(tag==7||tag==10)stream.Position+=8;
                            else break;
                        }
                        e.Tags = SuggestionTags(storeTags);
                        if(type!=null && type!="game" && type!="demo" && type!="mod" && type!="beta")Items.Remove(id);
                    }
                    stream.Position=end;
                }
            }
        }

        private static string CString(BinaryReader reader,long end)
        {
            var bytes=new List<byte>();
            while(reader.BaseStream.Position<end && bytes.Count<1048576)
            {
                byte b=reader.ReadByte();
                if(b==0)return Encoding.UTF8.GetString(bytes.ToArray());
                bytes.Add(b);
            }
            throw new InvalidDataException("Steam 元数据格式异常。");
        }

        internal static string CoverFile(string root,int appId)
        {
            string dir=Path.Combine(root,"appcache","librarycache");
            string sub=Path.Combine(dir,appId.ToString());
            try
            {
                var locations=new List<string>{sub};
                if(Directory.Exists(sub))
                    locations.AddRange(Directory.GetDirectories(sub).Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^[a-fA-F0-9]{40}$")
                        && (File.GetAttributes(f)&FileAttributes.ReparsePoint)==0));
                var files=locations.Where(Directory.Exists).SelectMany(f=>Directory.EnumerateFiles(f,"library_*"))
                    .Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^library_(600x900|capsule)(_[a-z0-9]+)*\.(jpg|png|webp)$",RegexOptions.IgnoreCase))
                    .OrderByDescending(f=>f.Contains("schinese")).ThenByDescending(f=>f.Contains("2x"));
                string found=files.FirstOrDefault();
                if(found!=null)return found;
                string old=Path.Combine(dir,appId+"_library_600x900.jpg");
                return File.Exists(old)?old:null;
            }
            catch(IOException){return null;} catch(UnauthorizedAccessException){return null;}
        }

        internal static string SaveCover(string directory,string source)
        {
            if(String.IsNullOrEmpty(source))return null;
            try
            {
                var file=new FileInfo(source);
                if(!file.Exists||file.Length>KunCatalog.MaxImageBytes||file.Length<16)return null;
                byte[] data=File.ReadAllBytes(source);
                string ext=KunCatalog.ImageExtension(data);
                if(ext==null)return null;
                string target=Guid.NewGuid().ToString("N")+ext;
                File.WriteAllBytes(Path.Combine(directory,target),data);
                return target;
            }
            catch(IOException){return null;} catch(UnauthorizedAccessException){return null;}
        }
    }
}
