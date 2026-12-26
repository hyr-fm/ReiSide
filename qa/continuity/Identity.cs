using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

internal static partial class Probe {
    const string Name="绫波丽", Old="凌波丽";
    static bool Named(string text){
        return text.Contains(Name)&&!text.Contains(Old);
    }
    static string Labels(DependencyObject root){
        var label=root as TextBlock;
        if(label!=null)return label.Text;
        return string.Join("\n",LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().Select(Labels));
    }
    static void Windows(object store){
        var product=FileVersionInfo.GetVersionInfo(inputPath);
        Check(Named(Path.GetFileName(inputPath))&&Named(product.FileDescription)&&Named(product.ProductName),"EXE name and properties");
        Init();
        Call(pet,"MakeTray");Call(pet,"PopulateTray");
        var tray=Read<Forms.NotifyIcon>(pet,"tray");
        Check(!tray.Visible&&Named(tray.Text)&&tray.ContextMenuStrip.Items.ContainsKey("settings"),"tray identification and settings");
        Check(Named(pet.Title)&&Named(frozen.Title)&&frozen.Title.Contains("ReiSide"),"pet and settings");
        string home=Labels(Read<Panel[]>(frozen,"pages")[0]);
        Check(Named(home)&&home.Contains("ReiSide")&&home.Contains("v"+assembly.GetName().Version.ToString(3)),"settings home product and version");
        string about=Labels(Read<Panel[]>(frozen,"pages")[3]);
        Check(Named(about)&&about.Contains("ReiSide"),"about");
        var connection=(Window)Activator.CreateInstance(assembly.GetType("ChatWindow"),flags,null,new object[]{store,null,true},null);
        Check(Named(connection.Title)&&connection.Title.Contains("ReiSide")&&Labels(connection).Contains(connection.Title),"connection identity");
        Call(connection,"ShutdownPanel");
        var chat=(Window)Make("ChatWindow",store,null);
        Call(chat,"Navigate","intro");
        Check(Named(chat.Title)&&Named(Labels(Read<Panel>(chat,"stage"))),"first meeting");
        Call(chat,"Navigate","chat");
        Check(Named(Labels(chat)),"chat header");
        Call(chat,"ShutdownPanel");
        Console.WriteLine("EXE, pet, hidden tray and menu, settings, ReiSide, introduction and chat OK");
    }
    static void Interactions(object store,string name){
        Func<string,string> send=s=>((Task<string>)Call(store,"ReplyAsync",s)).GetAwaiter().GetResult();
        Check(send(name).Length>0&&send(name+"，早安").Contains("早"),"greeting "+name);
        Check(Named(send(name+"，你叫什么？"))&&Named(send("你是真的"+name+"吗？")),"introduction "+name);
        Call(life,"ReactToMessage",name+"，请给我画只猫。");
        Check(Read<string>(life,"Pose")=="drawing","action "+name);
        Call(life,"ReactToMessage","一起专注十五分钟，"+name);
        Check(Read<bool>(life,"Focusing"),"focus "+name);
        Call(life,"ReactToMessage",name+"，不要结束专注");
        Check(Read<bool>(life,"Focusing"),"negation "+name);
        Call(life,"ReactToMessage",name+"，结束专注");
        Check(!Read<bool>(life,"Focusing"),"end focus "+name);
        send(name+"，请记住蓝色便签");
        var notes=Read<IList>(store,"Memories");
        Check(notes.Count==1&&Read<string>(notes[0],"Text")=="蓝色便签","save "+name);
        send(name+"，别忘掉蓝色便签");
        Check(Read<IList>(store,"Memories").Count==1,"negated deletion "+name);
        send(name+"，请忘掉蓝色便签");
        Check(Read<IList>(store,"Memories").Count==0,"delete "+name);
        Console.WriteLine(name+" | identity, gesture, focus, memory and negations OK");
    }
    // Inspect the actual HTTP request. No API key or external model.
    static string Prompt(object store,string input,string answer){
        var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        try{
            string url="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/v1";
            Call(store,"Configure",true,"Local",url,"test","");
            var incoming=server.AcceptTcpClientAsync();
            var reply=(Task<string>)Call(store,"ReplyAsync",input);
            Check(incoming.Wait(5000),"loopback request missing");
            using(var client=incoming.Result)
            using(var stream=client.GetStream()){
                stream.ReadTimeout=stream.WriteTimeout=5000;
                // Preserve Content-Length byte offsets until the UTF-8 body is complete.
                var wire=Encoding.GetEncoding(28591);
                var reader=new StreamReader(stream,wire,false);
                var writer=new StreamWriter(stream,Encoding.ASCII){AutoFlush=true};
                int size=0;
                string header;
                while(!string.IsNullOrEmpty(header=reader.ReadLine())){
                    if(header.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))size=int.Parse(header.Split(':')[1]);
                    if(header.StartsWith("Expect:",StringComparison.OrdinalIgnoreCase))writer.Write("HTTP/1.1 100 Continue\r\n\r\n");
                }
                Check(size>0&&size<65536,"request size");
                char[] body=new char[size];
                Check(reader.ReadBlock(body,0,size)==size,"incomplete request");
                var json=new JavaScriptSerializer();
                var payload=(IDictionary)json.DeserializeObject(Encoding.UTF8.GetString(wire.GetBytes(body)));
                var messages=(IList)payload["messages"];
                var role=(IDictionary)messages[0];
                Check((string)role["role"]=="system"&&Named((string)role["content"]),"model identity");
                Check((string)((IDictionary)messages[messages.Count-1])["content"]==input,"user message rewritten");
                if(answer==null)writer.Write("HTTP/1.1 503 Unavailable\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
                else{
                    byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(new {choices=new[]{new {message=new {content=answer}}}}));
                    writer.Write("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
                    stream.Write(bytes,0,bytes.Length);
                }
            }
            return reply.GetAwaiter().GetResult();
        }finally{server.Stop();}
    }
    static void Run(){
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        Check(!Read<bool>(store,"Online")&&!Read<bool>(store,"HasKey"),"fresh offline profile");
        Windows(store);
        Interactions(store,Name);Interactions(store,Old);
        frozen.Close();pet.Close();
        string quote="。你刚才写的是「"+Old+"」。";
        string response=Prompt(store,Old+"，你是谁？","我是"+Old+quote);
        Check(response=="我是"+Name+"，你刚才写的是「"+Old+"」"&&Read<string>(Read<IList>(store,"History").Cast<object>().Last(),"Text")==response,
            "normalize only the new introduction");
        Check(Prompt(store,"早安。","早。今天也慢慢来。")=="早，今天也慢慢来","only format new companion text");
        var history=Read<IList>(store,"History");
        Check(Read<string>(history[history.Count-2],"Text")=="早安。","do not reformat user history");
        Check(Named(Prompt(store,Name+"，你叫什么？",null)),"offline fallback");
        Console.WriteLine("Loopback | model identity, quoted name, unchanged input and offline fallback OK");
    }
}
