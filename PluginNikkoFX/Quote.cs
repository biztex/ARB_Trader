using MessagePack;
using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using WebSocket4Net;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.Security.Authentication;

namespace PluginNikkoFX
{ 
    class ConnectJson
    {
        public string companyId= "101";
        public string channel = "25";
        public string appliVer = "4.0.0";
        public string apiKey = "1234567890";
    }

    class SessionKey
    {
        public string authSeed { get; set; }
        public string message { get; set; }
        public string result { get; set; }
        public string sessionId { get; set; }
    }

    class ResultKey
    {
        public string message { get; set; }
        public string result { get; set; }
    }

    class LoginJson
    {
        public string sessionId { get; set; }
        public string userId { get; set; }
    }

    class FilterJson
    {
        public string sessionId { get; set; }
        public string symbolCodes { get; set; }
    }

    class HeartbeatJson
    {
        public string sessionId { get; set; }
    }

    class RateJson
    {
        public decimal bidRate { get; set; }
        public int SymbolCode { get; set; }
        public string seq { get; set; }
        public string calcTime { get; set; }
        public decimal askRate { get; set; }
        public string kind { get; set; }
    }

    class BidAsk
    {
        public decimal bid { get; set; }
        public decimal ask { get; set; }
    }

    public class Quote
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);


        private static List<IHost> _hosts = new List<IHost>();

        private IHost _host;
        private int _brokerid;
        private bool stop;
        private System.Threading.Timer heartbeatTimer;
        //private System.Threading.Timer connectTimer;
        private string _sessionid = null;
        private string _authkey = null;
        private CookieContainer _cookies;
        private string _userId;
        public const int BUY = 0;
        public const int SELL = 1;

        private WebSocket4Net.WebSocket ws_quote;
        private System.Threading.Timer reconnectTimer;
        private Dictionary<int, string> _id2symbol;

        private int _idx;
        private Main _main;

        private Dictionary<string, BidAsk> nowrate = new Dictionary<string, BidAsk>();
        private string _agent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/90.0.4430.212 Safari/537.36";
        public bool _responed = false;
        private ManualResetEvent _orevent = new ManualResetEvent(false);

        public Quote(IHost h, Main main, int id, CookieContainer cookies, string uid, Dictionary<int, string> id2symbol, ref ManualResetEvent oevent)
        {
            _host = h;
            _main = main;
            _brokerid = id;
            _cookies = cookies;
            _userId = uid;
            _id2symbol = id2symbol;
            _orevent = oevent;
            stop = false;
            reconnectTimer = new System.Threading.Timer(reconnectProc, null, Timeout.Infinite, Timeout.Infinite);
            heartbeatTimer = null;// new System.Threading.Timer(heartbeatProc, null, Timeout.Infinite, Timeout.Infinite);
            Task.Run(() => connect());
        }
        private string calcMd5(string srcStr)
        {

            System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create();

            // md5ハッシュ値を求める
            byte[] srcBytes = System.Text.Encoding.UTF8.GetBytes(srcStr);
            byte[] destBytes = md5.ComputeHash(srcBytes);

            // 求めたmd5値を文字列に変換する
            System.Text.StringBuilder destStrBuilder;
            destStrBuilder = new System.Text.StringBuilder();
            foreach (byte curByte in destBytes)
            {
                destStrBuilder.Append(curByte.ToString("x2"));
            }

            // 変換後の文字列を返す
            return destStrBuilder.ToString();
        }

        private void connect()
        {

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://nikkofxpush.smbcnikko.co.jp/push-server-ws/control/connect");
                req.Method = "POST";

                ConnectJson conj = new ConnectJson();


                string condata = JsonConvert.SerializeObject(conj);
                
                byte[] data = Encoding.ASCII.GetBytes(condata);

                req.ContentType = "application/json";
                req.Accept = "application/json, text/javascript, */*";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Origin", "https://nikkofxgweb.smbcnikko.co.jp");
                req.Host = "nikkofxpush.smbcnikko.co.jp";
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/";
                req.KeepAlive = true;
                req.CookieContainer = _cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                string text = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("SHIFT-JIS")))
                    {
                        text = reader.ReadToEnd();
                        Console.WriteLine(text);
                    }

                }
                SessionKey skey = JsonConvert.DeserializeObject<SessionKey>(text);
                _sessionid = skey.sessionId;
                _authkey = calcMd5(conj.companyId + ":" + conj.apiKey + ":" + skey.authSeed + ":" + skey.sessionId);


                req = (HttpWebRequest)WebRequest.Create("https://nikkofxpush.smbcnikko.co.jp/push-server-ws/control/login");
                req.Method = "POST";

                LoginJson loginj = new LoginJson();
                loginj.sessionId = _sessionid;
                loginj.userId = _userId;
                string logindata = JsonConvert.SerializeObject(loginj);
                data = Encoding.ASCII.GetBytes(logindata);
                req.ContentType = "application/json";
                req.Accept = "application/json, text/javascript, */*";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Authorization", _authkey);
                col.Add("Origin", "https://nikkofxgweb.smbcnikko.co.jp");
                req.Host = "nikkofxpush.smbcnikko.co.jp";
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/";
                req.KeepAlive = true;
                req.CookieContainer = _cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                text = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("SHIFT-JIS")))
                    {
                        text = reader.ReadToEnd();
                        Console.WriteLine("login:"+text);
                    }

                }
                ResultKey result = JsonConvert.DeserializeObject<ResultKey>(text);
                if (result.result != "OK")
                {
                    log.Error("error:" + result.message);
                    _host.SetError("接続エラーです。:" + result.message);
                    return;
                }

                DateTime now = DateTime.Now;
                getInfoList($"https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/orders?orderReceivedDateTimeFrom={(now - new TimeSpan(7, 0, 0, 0)).ToString("yyyyMMdd")}&orderReceivedDateTimeTo={now.ToString("yyyyMMdd")}&pageIndex=1&_={CBase.GetCurrentMilli()}");
                getInfoList($"https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/informations?pageIndex=1&pageRowSize=10&deliveryDateFrom=&deliveryDateTo=&_={CBase.GetCurrentMilli()}");
                
                req = (HttpWebRequest)WebRequest.Create("https://nikkofxpush.smbcnikko.co.jp/push-server-ws/control/filtering");
                req.Method = "POST";

                FilterJson filterj = new FilterJson();
                filterj.sessionId = _sessionid;
                filterj.symbolCodes = "[2001,2003,2002,2004,2007,2045,2008,2006,2037,2005,2092,2044,2009,2043,2038,2010,2011,2012,2041,2032,2021,2024,2046,2022,2047,2034,2023,2018]";

                string filterdata = string.Format("\"sessionId\" : \"{0}\",\"symbolCodes\" : \"{1}\"", _sessionid, filterj.symbolCodes);//JsonConvert.SerializeObject(filterj);
                data = Encoding.ASCII.GetBytes("{" + filterdata + "}");
                req.ContentType = "application/json";
                req.Accept = "application/json, text/javascript, */*";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Authorization", _authkey);
                col.Add("Origin", "https://nikkofxgweb.smbcnikko.co.jp");
                req.Host = "nikkofxpush.smbcnikko.co.jp";
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/";
                req.KeepAlive = true;
                req.CookieContainer = _cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                text = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("SHIFT-JIS")))
                    {
                        text = reader.ReadToEnd();
                        Console.WriteLine("filter:"+text);
                    }

                }
                result = JsonConvert.DeserializeObject<ResultKey>(text);
                if (result.result != "OK")
                {
                    log.Error("error:" + result.message);
                    _host.SetError("接続エラーです。:" + result.message);
                    return;
                }

                connect_quote();


            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                _host.SetErrorAndRestart("接続に問題が発生したため再接続します", 3);

            }
        }

        public void GetOrderList(int mode)
        {
            DateTime now = DateTime.Now;
            if (mode == 0)
            {
                getInfoList($"https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/allorders?ps=1&pl=1&sl=1&ol=1&ai=1&_={CBase.GetCurrentMilli()}");

            }
            getInfoList($"https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/orders?orderReceivedDateTimeFrom={(now - new TimeSpan(7, 0, 0, 0)).ToString("yyyyMMdd")}&orderReceivedDateTimeTo={now.ToString("yyyyMMdd")}&pageIndex=1&_={CBase.GetCurrentMilli()}");

        }

        private void getInfoList(string url)
        {
            HttpWebRequest req;
            WebHeaderCollection col;

            try
            {
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");

                req.KeepAlive = true;
                req.Host = "nikkofxgweb.smbcnikko.co.jp";
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/main";

                req.Accept = "application/json, text/javascript, */*; q=0.01";
                req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = _cookies;
                string text;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {
                            text = reader.ReadToEnd();
                        }
                    }
                }
            }catch(Exception e)
            {
                log.Error(e.Message);
            }
    
        }

        private void connect_quote()
        {
            List<KeyValuePair<string, string>> cookie = new List<KeyValuePair<string, string>>();
            CookieCollection cc = _cookies.GetCookies(new Uri("https://fx20.sysfx2.kabu.co.jp/"));// fxop2"));
            foreach (System.Net.Cookie ck in cc)
            {
                KeyValuePair<string, string> kp = new KeyValuePair<string, string>(ck.Name, ck.Value);
                cookie.Add(new KeyValuePair<string, string>(ck.Name, ck.Value));
            } 

            string url = "wss://nikkofxpush.smbcnikko.co.jp/push-server-ws/wsock";
            ws_quote = new WebSocket(url,"",cookie, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);//, "js.lightstreamer.com");//, _cookies);
            //ws_quote.AllowUnstrustedCertificate = true;
            //ws.AutoSendPingInterval=3000;
            //ws.EnableAutoSendPing = true;
            //ws_quote.SupportBinary = true;
            ws_quote.Opened += new EventHandler(websocket_Opened);
            ws_quote.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            ws_quote.Closed += new EventHandler(websocket_Closed);
            ws_quote.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            ws_quote.DataReceived += new EventHandler<DataReceivedEventArgs>(websocket_DataReceived);
            ws_quote.Open();

        }

        public void Stop()
        {
            log.Debug("Start");
            stop = true;
            if (ws_quote != null)
            {
                ws_quote.Close();
            }
            ws_quote = null;
            log.Debug("End");
        }
        private void websocket_Opened(object sender, EventArgs e)
        {
            log.Debug("Start");
            JObject json = new JObject();
            json.Add("kind", "ARQ");
            json.Add("sessionId", _sessionid);
            json.Add("authKey", _authkey);
            json.Add("messageType", 4);

            //string m = $"{{\"kind\":\"ARQ\",\"sessionId\":\"{_sessionid}\",\"authKey\":\"{_authkey}\",\"messageType\":4}}";// json.ToString();// JsonConvert.SerializeObject(json.ToString());
            //ws_quote.Send(m);
            //Console.WriteLine(m);

            ws_quote.Send(json.ToString());
        }

        private void websocket_Error(object sender, SuperSocket.ClientEngine.ErrorEventArgs e)
        {
            if (!stop)
            {
                reconnectTimer.Change(1000, Timeout.Infinite);
            }
        }

        private void reconnectProc(object obj)
        {
            connect_quote();
        }

        private void websocket_Closed(object sender, EventArgs e)
        {
            log.Info(e.ToString());
            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
                heartbeatTimer = null;

            }
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
            Console.WriteLine(e.Message);
            //receiveData(e.Message);
        }

        private void websocket_DataReceived(object sender, DataReceivedEventArgs e)
        {
            receiveData(e.Data);


        }

        private void receiveData(byte[] data)
        {
            _idx = -1;
            try
            {
               // Console.WriteLine(System.Text.Encoding.ASCII.GetString(data));
                var sdata = decode(data);
                if (sdata != null)
                {
                    if (sdata.GetType() == typeof(string))
                    {
                        //Console.WriteLine((string)sdata);
                        if (((string)sdata)[0] == 'M')
                        {
                            string[] items = ((string)sdata).Substring(1).Split(';');
                            foreach (string item in items)
                            {
                                string[] rate = item.Split(',');
                                string symbol;
                                if (_id2symbol.TryGetValue(int.Parse(rate[2]), out symbol))
                                {
                                    decimal bid = decimal.Parse(rate[1]);
                                    decimal ask = decimal.Parse(rate[0]);
                                    //Task.Run(() =>
                                   // {
                                        if (nowrate.ContainsKey(symbol))
                                        {
                                            nowrate[symbol].bid = bid;
                                            nowrate[symbol].ask = ask;
                                        }
                                        else
                                        {
                                            BidAsk ba = new BidAsk();
                                            ba.bid = bid;
                                            ba.ask = ask;
                                            nowrate.Add(symbol, ba);
                                        }
                                        _host.UpdateRates(_brokerid, symbol, bid, ask, null);
                                    //});                                

                                }
                            }
                        }
                        else
                        {
                            // Console.WriteLine((string)sdata);
                        }

                    }
                    else
                    {
                        object kind = null;
                        ((Dictionary<string, object>)sdata).TryGetValue("kind", out kind);
                        if (((string)kind).Equals("ORD"))
                        {
                            object ord = null;
                            ((Dictionary<string, object>)sdata).TryGetValue("ord", out ord);
                            if(ord != null)
                            {
                                List<object> lst =(List <object>) ord;
                                if (lst.Count > 0)
                                {
                                    Dictionary<string, object> dt = (Dictionary<string, object>)lst[0];
                                    object eq = null;
                                    if (dt.TryGetValue("eq", out eq))
                                    {
                                        _main._result = new OrderResult();
                                        _main._result.Contracts = new List<ContractInfo>();
                                        _main._result.Date = DateTime.Now;
                                        if (!string.IsNullOrEmpty((string)eq))
                                        {
                                            ContractInfo con = new ContractInfo();
#if DEBUG
                                            con.Lots = int.Parse((string)eq);
#else
                                            con.Lots = int.Parse((string)eq)/100;
#endif
                                            con.Rate = decimal.Parse((string)dt["ep"]);
                                            _main._result.Contracts.Add(con);
                                        }
                                        else
                                        {
                                            _main._result.Status = OrderResult.STAUS_ERROR;
                                            _main._result.Error = new List<ErrorInfo>();
                                            ErrorInfo ei = new ErrorInfo(OrderResult.ERROR_SLIPPED, "注文できませんでした");
                                            _main._result.Error.Add(ei);

                                        }
                                    }
                                }

                            }
                            _responed = true;
                            _orevent.Set();
                        }
                        else
                        {
                            //Console.WriteLine(sdata.ToString());
                            bool isARS = false;
                            bool isOK = false;
                            foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)sdata)
                            {
                                Console.WriteLine($"{kv.Key},{kv.Value}");
                                if (kv.Key.Equals("kind") && kv.Value.Equals("ARS"))
                                {
                                    isARS = true;

                                }
                                if (kv.Key.Equals("result") && kv.Value.Equals("OK"))
                                {
                                    isOK = true;
                                }
                            }
                            if (isARS)
                            {
                                if (isOK)
                                {
                                    if (heartbeatTimer == null)
                                    {
                                        heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 10 * 1000, 10 * 1000);
                                        Console.WriteLine("Heartnbeat start");
                                    }
                                }
                                else
                                {
                                    ws_quote.Close();
                                }

                            }
                        }
                    }
                }
                else
                {
                    log.Info("return null");
                }
            }catch(Exception e)
            {
                log.Error(e.Message);
            }

        }

  
         public decimal GetBidAsk(string symbol,int side)
        {
            if (side == BUY)
            {
                return nowrate[symbol].bid;
            }
            return nowrate[symbol].ask;
        }
        private object decode(byte[] _buf)
        {
            //Console.WriteLine(System.Text.Encoding.ASCII.GetString(_buf));
            //int size;
            // int i;
            // int iz;
            int num = 0;
           // int sign;
            //int exp;
            //int frac;
            byte[] ary;
            //int hash;
            byte[] buf = _buf;
            int type = buf[++_idx];
            if (type >= 0xe0)
            {
                return null;
            }
            if (type < 0xc0)
            {
                if (type < 0x80)
                {
                    return null;
                }
                if (type < 0x90)
                {
                    num = type - 0x80;
                    type = 0x80;
                }
                else if (type < 0xa0)
                {
                    num = type - 0x90;
                    type = 0x90;
                }
                else
                {
                    num = type - 0xa0;
                    type = 0xa0;
                }
            }
            switch (type)
            {
                case 0xc0:
                    return null;
                case 0xc2:
                    return null;
                case 0xc3:
                    return null;
                case 0xca:
                   /*num = buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx];
                    sign = num & 0x80000000;
                    exp = (num >> 23) & 0xff;
                    frac = num & 0x7fffff;
                    if (!num || num === 0x80000000)
                    {
                        return 0;
                    }
                    if (exp === 0xff)
                    {
                        return frac ? NaN : Infinity;
                    }   */
                    return null;// (sign ? -1 : 1) * (frac | 0x800000) * Math.Pow(2, exp - 127 - 23);
                case 0xcb:
                    /*num = buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx];
                    sign = num & 0x80000000;
                    exp = (num >> 20) & 0x7ff;
                    frac = num & 0xfffff;
                    if (!num || num === 0x80000000)
                    {
                        _idx += 4;
                        return 0;
                    }
                    if (exp === 0x7ff)
                    {
                        _idx += 4;
                        return frac ? NaN : Infinity;
                    }
                    num = buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx]; */
                    return null;// (sign ? -1 : 1) * ((frac | 0x100000) * Math.Pow(2, exp - 1023 - 20) + num * Math.Pow(2, exp - 1023 - 52));
                case 0xcf:
                    /*num = buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx];*/
                    return null;// num * 0x100000000 + buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx];
                case 0xce:
                    //num += buf[++_idx] * 0x1000000 + (buf[++_idx] << 16);
                    goto case 0xcd;
                case 0xcd:
                    //num += buf[++_idx] << 8;
                    goto case 0xcc;
                case 0xcc:
                    return null;// num + buf[++_idx];
                case 0xd3:
                    /*num = buf[++_idx];
                    if (num & 0x80)
                    {
                        return ((num ^ 0xff) * 0x100000000000000 + (buf[++_idx] ^ 0xff) * 0x1000000000000 + (buf[++_idx] ^ 0xff) * 0x10000000000 + (buf[++_idx] ^ 0xff) * 0x100000000 + (buf[++_idx] ^ 0xff) * 0x1000000 + (buf[++_idx] ^ 0xff) * 0x10000 + (buf[++_idx] ^ 0xff) * 0x100 + (buf[++_idx] ^ 0xff) + 1) * -1;
                    }    */
                    return null;// num * 0x100000000000000 + buf[++_idx] * 0x1000000000000 + buf[++_idx] * 0x10000000000 + buf[++_idx] * 0x100000000 + buf[++_idx] * 0x1000000 + buf[++_idx] * 0x10000 + buf[++_idx] * 0x100 + buf[++_idx];
                case 0xd2:
                    /*num = buf[++_idx] * 0x1000000 + (buf[++_idx] << 16) + (buf[++_idx] << 8) + buf[++_idx];*/
                    return null;// num < 0x80000000 ? num : num - 0x100000000;
                case 0xd1:
                    // num = (buf[++_idx] << 8) + buf[++_idx];
                    return null;// num < 0x8000 ? num : num - 0x10000;
                case 0xd0:
                    //num = buf[++_idx];
                    return null;// num < 0x80 ? num : num - 0x100;
                case 0xdb:
                    num += buf[++_idx] * 0x1000000 + (buf[++_idx] << 16);
                    goto case 0xda;
                case 0xda:
                    num += buf[++_idx] << 8;
                    goto case 0xd9;
                case 0xd9:
                    num += buf[++_idx];
                    goto case 0xa0;
                case 0xa0:
                    ary = new byte[num];
                    int wp = 0;
                    int i = 0; 
                    int iz = 0;
                    try
                    {
                        for (i = _idx, iz = i + num; i < iz;)
                        {
                            byte c = buf[++i];
                            ary[wp++] = (byte)((c < 0x80) ? c : (((c < 0xe0) ? ((c & 0x1f) << 6 | (buf[++i] & 0x3f)) : ((c & 0x0f) << 12 | (buf[++i] & 0x3f) << 6 | (buf[++i] & 0x3f)))));
                        }
                        _idx = i;
                    }catch(Exception e)
                    {
                        log.Error(e.Message);
                    }
                    return System.Text.Encoding.ASCII.GetString(ary);// wp < 10240 ? _toString.apply(null, ary) : byteArrayToByteString(ary);
                case 0xc6:
                   // num += buf[++_idx] * 0x1000000 + (buf[++_idx] << 16);
                    goto case 0xc5;
                case 0xc5:
                  // num += buf[++_idx] << 8;
                    goto case 0xc4;
                case 0xc4:
                    /*num += buf[++_idx];
                    var end = ++_idx + num var ret = buf.slice(_idx, end);
                    _idx += num;*/
                    return null;// ret;
                case 0xdf:
                    num += buf[++_idx] * 0x1000000 + (buf[++_idx] << 16);
                    goto case 0xde;
                case 0xde:
                    num += (buf[++_idx] << 8) + buf[++_idx];
                    goto case 0x80;
                case 0x80:
                     Dictionary<string,object> hash = new Dictionary<string,object>();
                     while (num-->0)
                     {
                        wp = 0;
                        int size = buf[++_idx] - 0xa0;
                        ary = new byte[size];
                        for (i = _idx, iz = i + size; i < iz;)
                         {
                            byte c = buf[++i];
                            ary[wp++] = (byte)((c < 0x80) ? c : (((c < 0xe0) ? ((c & 0x1f) << 6 | (buf[++i] & 0x3f)) : ((c & 0x0f) << 12 | (buf[++i] & 0x3f) << 6 | (buf[++i] & 0x3f)))));
                        }
                        _idx = i;
                        hash[System.Text.Encoding.ASCII.GetString(ary)] = decode(_buf);
                     } 
                    return hash;
                case 0xdd:
                    num += buf[++_idx] * 0x1000000 + (buf[++_idx] << 16);
                    goto case 0xdc;
                case 0xdc:
                    num += (buf[++_idx] << 8) + buf[++_idx];
                    goto case 0x90;
                case 0x90:
                    List<object> lst = new List<object>();// new byte[num];
                    while (num-->0)
                    {
                        lst.Add(decode(_buf));
                    } 
                    foreach(object o in lst)
                    {
                        Console.WriteLine(o.ToString());
                    }
                    return lst;
            }
            return null;

        }


        private void heartbeatProc(object obj)
        {
            try
            {
                log.Debug("Start");
                JObject json = new JObject();
                json.Add("kind", "BCN");
                json.Add("sessionId", _sessionid);
                json.Add("authKey", _authkey);

                //string m = $"{{\"kind\":\"ARQ\",\"sessionId\":\"{_sessionid}\",\"authKey\":\"{_authkey}\"}}";// json.ToString();// JsonConvert.SerializeObject(json.ToString());
                //ws_quote.Send(m);
                string m = JsonConvert.SerializeObject(json, Formatting.None);
                ws_quote.Send(m);
                Console.WriteLine("Heartbeat******"+m);
            }
            catch (Exception e)
            {
                log.Error("Heartbeat error:" + e.Message);
                //_host.SetErrorAndRestart("接続に問題が発生したため再接続します", 3);

            }
        }

        public bool logout()
        {
            log.Debug("Start");
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/logout");
                req.Method = "POST";


                string param = "";
                Dictionary<string, string> dic = new Dictionary<string, string>();
                dic["keepSession"] = "false";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);
                param = param.Substring(0, param.Length - 1);
                Console.WriteLine(param);
                byte[] data = Encoding.ASCII.GetBytes(param);


                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://nikkofxgweb.smbcnikko.co.jp");

                req.Host = "nikkofxgweb.smbcnikko.co.jp";
                req.KeepAlive = true;
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/main";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = _cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    string text = "";
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                            text += reader.ReadToEnd();
                        if (text != "")
                        {
                            if (text.IndexOf("ログアウト") < 0)
                            {
                                log.Info("not logouted ");
                            }
                        }

                    }
                }
   
            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                return false;
            }

            return true;
        }


    }
}
