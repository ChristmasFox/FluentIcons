using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
partial class Studio {
 public class ApiConfig {
 public int Kind;
 public string Url="",Model="",Secret="";
 public bool Auto;
 public bool Gemini {get{return Kind==2;}}
 public string BaseUrl(){
 Uri u;string s=Url.Trim().TrimEnd('/');
 if(s.EndsWith("/images/edits"))s=s.Substring(0,s.Length-13);
 if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||
 !(u.Scheme=="https"||(u.Scheme=="http"&&u.IsLoopback)))throw new Exception("请输入 HTTPS 地址，本机允许 HTTP。地址中不能带密钥。");
 if(Kind==0&&!u.IsLoopback)throw new Exception("本地服务须使用回环地址");
 if(Kind==1&&s!="https://api.openai.com/v1"||Kind==2&&s!="https://generativelanguage.googleapis.com/v1beta")throw new Exception("官方服务地址不匹配");
 return u.AbsoluteUri.TrimEnd('/');}
 public string Key(){
 if(!string.IsNullOrWhiteSpace(Secret))return Secret.Trim();
 return (Kind==1?Environment.GetEnvironmentVariable("OPENAI_API_KEY"):Kind==2?Environment.GetEnvironmentVariable("GEMINI_API_KEY"):"")??"";}
 public HttpClient Client(){
 BaseUrl();string k=Key();if(Kind!=0&&k=="")throw new Exception("请先填写 API Key");
 var h=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=Kind!=0});
 h.Timeout=TimeSpan.FromMinutes(5);h.MaxResponseContentBufferSize=33554432;
 if(k!=""){if(Gemini)h.DefaultRequestHeaders.Add("x-goog-api-key",k);else h.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",k);}
 return h;}
 }
 static string ApiPath(){return Path.Combine(data,"image-api.dat");}
 static readonly JavaScriptSerializer ConfigJson=new JavaScriptSerializer();
 static ApiConfig ReadApi(){
 try{if(File.Exists(ApiPath()))return ConfigJson.Deserialize<ApiConfig>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(ApiPath()),null,DataProtectionScope.CurrentUser)));}catch{}
 var url=GameOption("ENDPOINT");var model=GameOption("MODEL");
 if(url!=""&&model!="")return new ApiConfig{Kind=url=="openai"?1:0,Url=url=="openai"?"https://api.openai.com/v1":url,Model=model,Auto=true};
 return new ApiConfig{Kind=1,Url="https://api.openai.com/v1",Model="gpt-image-2.5-flare",Auto=false};}
 static ApiConfig savedApi;static ApiConfig api{get{return savedApi??(savedApi=ReadApi());}set{savedApi=value;}}
 static void PersistApi(ApiConfig c){
 c.BaseUrl();if(c.Model.Trim()=="")throw new Exception("请填写图像编辑模型名");
 Directory.CreateDirectory(data);string tmp=ApiPath()+"."+Guid.NewGuid();
 File.WriteAllBytes(tmp,ProtectedData.Protect(Encoding.UTF8.GetBytes(ConfigJson.Serialize(c)),null,DataProtectionScope.CurrentUser));
 if(File.Exists(ApiPath()))File.Replace(tmp,ApiPath(),null);else File.Move(tmp,ApiPath());api=c;}
 public class GeminiPart{public GeminiBlob inlineData,inline_data;}
 public class GeminiBlob{public string data;}
 public class GeminiContent{public GeminiPart[] parts;}
 public class GeminiItem{public GeminiContent content;}
 public class GeminiResult{public GeminiItem[] candidates;}
 static async Task<byte[]> SendEdit(ApiConfig c,string prompt,byte[] original,byte[] reference,CancellationToken token){
 var serializer=new JavaScriptSerializer{MaxJsonLength=33554432};
 using(var http=c.Client()){
 string url=c.BaseUrl();HttpContent body;
 if(c.Gemini){
 var parts=new List<object>();parts.Add(new{text=prompt});
 foreach(var bytes in new[]{original,reference}.Where(x=>x!=null))parts.Add(new{inlineData=new{mimeType="image/png",data=Convert.ToBase64String(bytes)}});
 body=new StringContent(serializer.Serialize(new{contents=new[]{new{parts=parts}},generationConfig=new{responseModalities=new[]{"TEXT","IMAGE"}}}),Encoding.UTF8,"application/json");
 url+="/models/"+Uri.EscapeDataString(c.Model)+":generateContent";
 }else{
 var form=new MultipartFormDataContent();body=form;url+="/images/edits";
 form.Add(new StringContent(c.Model),"model");form.Add(new StringContent(prompt),"prompt");form.Add(new StringContent("1024x1024"),"size");
 if(c.Kind==1){form.Add(new StringContent("png"),"output_format");form.Add(new StringContent("transparent"),"background");}
 int i=0;foreach(var png in new[]{original,reference}.Where(x=>x!=null)){
 var part=new ByteArrayContent(png);part.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
 form.Add(part,reference==null?"image":"image[]",i++==0?"source.png":"style.png");}}
 using(body)using(var res=await http.PostAsync(url,body,token).ConfigureAwait(false)){
 if(!res.IsSuccessStatusCode)throw new Exception("HTTP "+(int)res.StatusCode+" · 请检查密钥、模型权限、额度和地址");
 string json=await res.Content.ReadAsStringAsync().ConfigureAwait(false),encoded=null;
 if(c.Gemini){var reply=serializer.Deserialize<GeminiResult>(json);
 foreach(var item in reply.candidates??new GeminiItem[0])if(item.content!=null)foreach(var p in item.content.parts??new GeminiPart[0]){
 var blob=p.inlineData??p.inline_data;if(blob!=null)encoded=blob.data;}}
 else{var reply=serializer.Deserialize<Reply>(json);if(reply.data!=null&&reply.data.Length>0)encoded=reply.data[0].b64_json;}
 if(string.IsNullOrWhiteSpace(encoded))throw new Exception("未收到内嵌图片，请检查模型是否支持图像编辑和 Base64 输出");
 byte[] result=Convert.FromBase64String(encoded);
 if(result.Length>3&&result[0]==255&&result[1]==216){
 var jpg=Decode(result);if(jpg.PixelWidth>4096||jpg.PixelHeight>4096)throw new Exception("图片太大");result=PngData(jpg);}
 return result;}}}

 static void ApiSettings(Window owner){
 var dlg=new Window{Title="Fluent Icons · AI 接口",Width=574,Height=Math.Min(690,SystemParameters.WorkArea.Height),MinWidth=460,MinHeight=420,Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Color("#F6F7F9"),FontFamily=owner.FontFamily,FontSize=14};
 BindTheme(dlg);
 var panel=new StackPanel{Margin=new Thickness(24,18,24,20)};dlg.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 panel.Children.Add(Label("AI 接口",23));
 Action<string> caption=text=>{var t=Label(text,13);t.Margin=new Thickness(0,12,0,5);panel.Children.Add(t);};
 caption("图像编辑服务");
 var kind=new ComboBox{ItemsSource=new[]{"本地服务 · OpenAI 兼容","OpenAI","Google Gemini","第三方 · OpenAI 兼容"},SelectedIndex=api.Kind,Height=34,VerticalContentAlignment=VerticalAlignment.Center};panel.Children.Add(kind);
 caption("接口地址 · Base URL");
 var host=new TextBox{Text=api.Url,IsReadOnly=api.Kind==1||api.Kind==2};panel.Children.Add(host);
 caption("图像编辑模型");var model=new TextBox{Text=api.Model};panel.Children.Add(model);
 caption("API Key · 保存时由当前 Windows 用户加密");var key=new PasswordBox{Password=api.Secret};panel.Children.Add(key);
 foreach(var box in new Control[]{host,model,key}){box.Padding=new Thickness(8,5,8,5);box.Background=Color("card");box.Foreground=Color("#202020");box.BorderBrush=Color("#536574");}
 var automatic=Choice("游戏预览时自动提交低清图标",api.Auto);automatic.Margin=new Thickness(0,14,0,4);panel.Children.Add(automatic);
 var tip=Label("启用后，每个未命中缓存的低清图标都可能产生费用。关闭时仅使用本地高清稿和离线超分。官方服务可留空密钥，改用对应的环境变量。",13,"#536574");tip.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tip);
 var msg=Label("测试连接只读取模型列表，不提交图标。",13);msg.Margin=new Thickness(0,14,0,12);msg.TextWrapping=TextWrapping.Wrap;panel.Children.Add(msg);
 var buttons=new WrapPanel();panel.Children.Add(buttons);
 kind.SelectionChanged+=(s,e)=>{int i=kind.SelectedIndex;key.Clear();automatic.IsChecked=false;host.IsReadOnly=i==1||i==2;
 host.Text=new[]{"http://localhost:8000/v1","https://api.openai.com/v1","https://generativelanguage.googleapis.com/v1beta",""}[i];
 model.Text=new[]{"local-model","gpt-image-2.5-flare","gemini-2.5-flash-image",""}[i];};
 host.TextChanged+=(s,e)=>{key.Clear();automatic.IsChecked=false;};
 Func<ApiConfig> current=()=>new ApiConfig{Kind=kind.SelectedIndex,Url=host.Text.Trim(),Secret=key.Password.Trim(),Model=model.Text.Trim(),Auto=automatic.IsChecked==true};
 var test=Btn("测试连接",()=>{});buttons.Children.Add(test);
 test.Click+=async(s,e)=>{try{var cfg=current();test.IsEnabled=false;msg.Text="正在读取模型列表…";
 using(var http=cfg.Client()){http.Timeout=TimeSpan.FromSeconds(12);
 using(var res=await http.GetAsync(cfg.BaseUrl()+"/models")){
 if(!res.IsSuccessStatusCode){msg.Text="HTTP "+(int)res.StatusCode+" · 请检查地址、密钥或服务是否支持列出模型";return;}
 var list=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await res.Content.ReadAsStringAsync());
 msg.Text=list!=null&&list.ContainsKey(cfg.Gemini?"models":"data")?"已收到模型列表。图像编辑权限需通过实际重绘验证。":"未识别模型列表格式";}}}
 catch(Exception ex){msg.Text="连接失败 · "+ex.Message;}finally{test.IsEnabled=true;}};
 buttons.Children.Add(Btn("清空密钥",()=>{key.Clear();automatic.IsChecked=false;msg.Text="保存后清除应用密钥。环境变量不受影响。";}));
 buttons.Children.Add(Btn("保存",()=>{try{var cfg=current();cfg.BaseUrl();if(cfg.Auto)using(cfg.Client()){}PersistApi(cfg);dlg.Close();}catch(Exception ex){msg.Text=ex.Message;}},true));
 dlg.Closed+=(s,e)=>key.Clear();dlg.ShowDialog();}
}
