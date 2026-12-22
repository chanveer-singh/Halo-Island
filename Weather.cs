using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Island {
 class Forecast {
  public string Query,City,Summary;
  public double Degrees,Latitude,Longitude,Wind,Gust,Bearing,Cover,Humidity,Precip,Visibility=20000; public bool Coordinates;
  public DateTime Updated;
  public int Code;
  public bool Day;
 }
 Forecast forecast;
 DateTime retryWeather;
 string weatherError="",loadingCity="";
 TextBlock skyReading,temperature,conditions,location,weatherStatus,weatherSymbol;
 TextBox cityInput;
 static Dictionary<string,object> FetchWeatherJson(string url){
  var req=(HttpWebRequest)WebRequest.Create(url);
  req.UserAgent="HaloIsland/1.2";req.Timeout=9000;req.ReadWriteTimeout=9000;req.AllowAutoRedirect=false;
  using(var response=(HttpWebResponse)req.GetResponse())
  using(var input=new StreamReader(response.GetResponseStream())){
   var serializer=new JavaScriptSerializer{MaxJsonLength=65536};
   return serializer.Deserialize<Dictionary<string,object>>(input.ReadToEnd());
  }
 }
 static string WeatherName(int code){
  if(code==0)return "Clear";
  if(code==1)return "Mostly clear";
  if(code==2)return "Partly cloudy";
  if(code==3)return "Overcast";
  if(code==45||code==48)return "Fog";
  if(code>=51&&code<=57)return "Drizzle";
  if(code>=61&&code<=67)return "Rain";
  if(code>=71&&code<=77)return "Snow";
  if(code>=80&&code<=82)return "Showers";
  if(code==85||code==86)return "Snow showers";
  if(code>=95)return "Thunderstorms";
  return "Current weather";
 }
 static Forecast Lookup(string city){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var data=FetchWeatherJson("https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&name="+Uri.EscapeDataString(city));
  var matches=data.ContainsKey("results")?data["results"] as System.Collections.IList:null;
  if(matches==null||matches.Count==0)throw new InvalidDataException();
  var place=(Dictionary<string,object>)matches[0];
  string coords="latitude="+Convert.ToDouble(place["latitude"]).ToString("0.000",CultureInfo.InvariantCulture)+"&longitude="+Convert.ToDouble(place["longitude"]).ToString("0.000",CultureInfo.InvariantCulture);
  var result=FetchWeatherJson("https://api.open-meteo.com/v1/forecast?"+coords+"&current=temperature_2m,weather_code,is_day,wind_speed_10m,wind_direction_10m,wind_gusts_10m,cloud_cover,relative_humidity_2m,precipitation,visibility");
  var now=(Dictionary<string,object>)result["current"];
  if(now["temperature_2m"]==null||now["weather_code"]==null)throw new IOException();
  int code=Convert.ToInt32(now["weather_code"]);
  Func<string,double,double> get=(key,fallback)=>now.ContainsKey(key)&&now[key]!=null?Convert.ToDouble(now[key]):fallback;
  return new Forecast{Coordinates=true,Latitude=Convert.ToDouble(place["latitude"]),Longitude=Convert.ToDouble(place["longitude"]),
   Wind=get("wind_speed_10m",0),Gust=get("wind_gusts_10m",0),Bearing=get("wind_direction_10m",270),Cover=get("cloud_cover",code>=3?90:code*27),
   Humidity=get("relative_humidity_2m",50),Precip=get("precipitation",0),Visibility=get("visibility",20000),Query=city,City=Clean(place["name"]+", "+place["country_code"]),Degrees=Convert.ToDouble(now["temperature_2m"]),Day=Convert.ToInt32(now["is_day"])==1,Code=code,Summary=WeatherName(code),Updated=DateTime.UtcNow};
 }
 string Degrees(Forecast f){
  return Math.Round(s.Fahrenheit?f.Degrees*1.8+32:f.Degrees).ToString("0")+(s.Fahrenheit?"°F":"°C");
 }
 async void RefreshWeather(){
  string city=s.WeatherCity;
  if(testing||String.IsNullOrWhiteSpace(city)||loadingCity!=""||DateTime.UtcNow<retryWeather)return;
  loadingCity=city;weatherError="";PaintWeather();
  try{
   var current=await Task.Run(()=>Lookup(city));
   if(s.WeatherCity==city){forecast=current;retryWeather=DateTime.UtcNow.AddMinutes(15);}
  }catch(Exception ex){
   if(s.WeatherCity==city){
    weatherError=ex is InvalidDataException?"City not found":"Weather offline";
    retryWeather=DateTime.UtcNow.AddMinutes(5);Error("Weather",ex);
   }
  }finally{
   loadingCity="";PaintWeather();
   if(!locked&&s.WeatherCity!=city&&(page=="Screen saver"||page=="saver"))RefreshWeather();
  }
 }
 void PaintWeather(){
  var f=forecast;
  bool good=f!=null&&f.Query==s.WeatherCity&&DateTime.UtcNow-f.Updated<TimeSpan.FromHours(1);
  string status=String.IsNullOrWhiteSpace(s.WeatherCity)?"Set city":weatherError!=""?weatherError:"Updating…";
  if(page=="Screen saver"&&weatherStatus!=null)
   weatherStatus.Text=good?f.City+"   ·   "+Degrees(f)+"   ·   "+f.Summary:status=="Set city"?"Enter a city to show weather.":status;
  if(page!="saver"||temperature==null)return;
  SetSky();
    skyReading.Text=good&&f.Coordinates?(f.Visibility<3000?"Visibility  "+(f.Visibility/1000).ToString("0.0")+" km":"Wind  "+f.Wind.ToString("0")+" km/h"):"";
  location.Text=good?f.City:status;
  temperature.Text=good?Degrees(f):"—";
  conditions.Text=good?(weatherError!=""?"Last known":f.Summary):s.WeatherCity==""?"In Settings":"Weather";
  bool daylight=good&&f.Coordinates?Daylight.At(DateTime.UtcNow,f.Latitude,f.Longitude).Sun.Altitude>-.83:good&&f.Day;weatherSymbol.Text=!good?"☁":f.Code<=1?(daylight?"☀":"☾"):f.Code<=48?"☁":f.Code>=95?"ϟ":f.Code>=71&&f.Code<=77||f.Code>=85?"❄":"☂";
 }
 void AddWeather(StackPanel panel){
  var card=new StackPanel{Width=105,VerticalAlignment=VerticalAlignment.Center};
  location=T("",10,true,dim);location.TextAlignment=TextAlignment.Center;
  var heading=Row();heading.HorizontalAlignment=HorizontalAlignment.Center;location.MaxWidth=86;heading.Children.Add(location);
  if(s.WeatherCity!=""){
   var link=Click("ⓘ",WeatherSource,15,"Open-Meteo · Weather source and licence");
   link.Height=17;((TextBlock)link.Child).FontSize=10;heading.Children.Add(link);
  }
  card.Children.Add(heading);
  var values=Row();values.HorizontalAlignment=HorizontalAlignment.Center;
  weatherSymbol=T("",21,true,accent);weatherSymbol.FontFamily=new FontFamily("Segoe UI Symbol");values.Children.Add(weatherSymbol);Gap(values,4);
  temperature=T("",23,true);values.Children.Add(temperature);card.Children.Add(values);
  conditions=T("",10,false,dim);conditions.TextAlignment=TextAlignment.Center;card.Children.Add(conditions);
  panel.Children.Add(Tile(card,13,soft,110,92));PaintWeather();RefreshWeather();
 }
 void WeatherSource(){
  System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://open-meteo.com/en/license"){UseShellExecute=true});
 }
 void WeatherOptions(StackPanel panel){
  var label=T("Weather city",14,true);label.Margin=new Thickness(0,13,0,5);panel.Children.Add(label);
  var row=Row();panel.Children.Add(row);
  cityInput=new TextBox{Width=235,MaxLength=80,Text=s.WeatherCity,FontSize=14,Padding=new Thickness(6)};
  row.Children.Add(cityInput);Gap(row,8);
  Action apply=()=>{
   string query=Clean(cityInput.Text);
   if(query!=s.WeatherCity){forecast=null;s.WeatherCity=query;weatherError="";}
   retryWeather=DateTime.MinValue;Save();PaintWeather();RefreshWeather();
  };
  cityInput.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;apply();}};
  row.Children.Add(Click("Apply",apply,78,"Save and check weather",true));
  var unit=Click(s.Fahrenheit?"°F":"°C",()=>{s.Fahrenheit=!s.Fahrenheit;apply();Refresh();},62,"Switch temperature units");
  row.Children.Add(unit);
  weatherStatus=T("",12,true,accent);weatherStatus.Margin=new Thickness(0,5,0,4);panel.Children.Add(weatherStatus);
  panel.Children.Add(T("Open-Meteo receives your city and its coordinates. Clear to disable.",12,false,dim));
  panel.Children.Add(Click("Weather data © Open-Meteo  ·  CC BY 4.0  ↗",WeatherSource,315,"Source and license"));
  PaintWeather();RefreshWeather();
 }
}
