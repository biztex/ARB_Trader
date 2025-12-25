using PluginBase;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HtmlAgilityPack;
using Newtonsoft.Json;
using System.Collections.Specialized;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
//using WebSocket4Net;


namespace PluginMONEX
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public  Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public  Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
#pragma warning disable CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private bool _demo = true;
#pragma warning restore CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
#pragma warning disable CS0414 // フィールド 'Main.callback' が割り当てられていますが、値は使用されていません
        private Manager callback = null;
#pragma warning restore CS0414 // フィールド 'Main.callback' が割り当てられていますが、値は使用されていません
        //public Dictionary<int, int> _lots = new Dictionary<int, int>();
        //public Dictionary<int, int> _sides = new Dictionary<int, int>();
#pragma warning disable CS0169 // フィールド 'Main.heartbeatTimer' は使用されていません
        private System.Threading.Timer heartbeatTimer;
#pragma warning restore CS0169 // フィールド 'Main.heartbeatTimer' は使用されていません
        private string jsessionid = null;
        private string secureKey = null;
        private Manager manager;
        private OrderResult _result;
        private JToken _resultbody;
        private ManualResetEvent _orevent = new ManualResetEvent(false);
        private string _id;
        //private string _password;
#pragma warning disable CS0108 // 'Main._rand' は継承されたメンバー 'CBase._rand' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        public System.Random _rand;
#pragma warning restore CS0108 // 'Main._rand' は継承されたメンバー 'CBase._rand' を非表示にします。非表示にする場合は、キーワード new を使用してください。
#pragma warning disable CS0649 // フィールド 'Main.allcloselot' は割り当てられません。常に既定値 0 を使用します
        private int allcloselot;
#pragma warning restore CS0649 // フィールド 'Main.allcloselot' は割り当てられません。常に既定値 0 を使用します
        private int _baseX;
        private int _baseY;

        private string _location;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"9999",  OrderResult.ERROR_OVERTIME},
            {"8888",  OrderResult.ERROR_NOPOSISION},
            {"FXTH0003",  OrderResult.ERROR_SLIPPED},
            {"1222",  OrderResult.ERROR_SHORTAGE},
            {"1227",  OrderResult.ERROR_CONCURRENT},
            {"1217",  OrderResult.ERROR_REJECTED}
        };
        public Main()
        {

           //string[] j = "[01113,1pgVdm,1L.3T,2CGYOAOMB407B,[-2,0,a,2,0,vg,0,0,],5,2CGYOAOMB407A,[-1,0,a,1,0,vg,0,0,],22,6o,50,9U6,1ug6,56i6]".Split(',');
           /* string regexp = @"([^:]+):([0-9]+)?(\+)?:([^:]+)?:?([\s\S]*)?";

            Packet packet = new Packet();
           Match pieces = Regex.Match("5:::{\"name\":\"price.AUD/JPY\",\"args\":[{\"meta\":{\"notificationType\":\"PRICE\"},\"body\":[\"31113, 1pgO9n, 1k.4P, 2CGYOOGVDRAUB,[-3, 0, a, 3, 0, vg, 0, 0,], a, 2CGYOOGVDRAUA,[-2, 0, a, 2, 0, vg, 0, 0,], w, 4u, 3u, 2Q7, 1nc7, 4$e7\"]}]}", regexp);

            string dt = pieces.Groups[5].Value;

            JObject opts = JObject.Parse(dt);

            JToken[] args = opts.SelectToken("args").ToArray();//.ToString();
             */
            if (_idToSymbol.Count == 0)
            {
                _idToSymbol.Add(0, "USDJPY");
                _idToSymbol.Add(1, "EURJPY");
                _idToSymbol.Add(2, "GBPJPY");
                _idToSymbol.Add(3, "AUDJPY");
                _idToSymbol.Add(4, "NZDJPY");
                _idToSymbol.Add(5, "CADJPY");
                _idToSymbol.Add(6, "CHFJPY");
                _idToSymbol.Add(7, "SGDJPY");
                _idToSymbol.Add(8, "EURUSD");
                _idToSymbol.Add(9, "GBPUSD");
                _idToSymbol.Add(10, "AUDUSD");
                _idToSymbol.Add(11, "ZARJPY");
                _idToSymbol.Add(12, "HKDJPY");

            }
            if (_symbolToId.Count == 0)
            {
                foreach (KeyValuePair<int, string> kv in _idToSymbol)
                {
                    _symbolToId.Add(kv.Value, kv.Key);
                }
            }
            _rand = new System.Random(1000);

        }
        override
        public string Name
        {
            get
            {
                return "MonexFX";
            }
        }
        override

        public string Prefix
        {
            get
            {
                return "MONEX";
            }
        }

        public bool Tradable { get { return false; } }
        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            //_lots.Clear();
           // _sides.Clear();
            _demo = dm;
            _dummy = dmy;
            _closeall = closeall;
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");

            _baseX = _rand.Next(950, 1600);
            _baseY = _rand.Next(400, 700);

            NameValueCollection headers = new NameValueCollection();
            string url = (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/";
            CookieCollection cc = cookies.GetCookies(new Uri(url));

            string cs = null;
            foreach (System.Net.Cookie cookie in cc)
            {
                KeyValuePair<string, string> kp = new KeyValuePair<string, string>(cookie.Name, cookie.Value);

                if (cs != null)
                {
                    cs += ",";
                }
                cs +=cookie.Name+"="+cookie.Value;                
            }


            headers.Set("Cookie", cs);
            _brokerid = ID;
            manager = new Manager(Host, this, jsessionid, _location, cookies, secureKey, _demo);

            manager.SetUri((_demo)? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/socket.io/1/?clientType=pc&t=" + GetCurrentMilli() : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/socket.io/1/?clientType=pc&t=" + GetCurrentMilli(), headers);

            manager.SetupEvents(symbols);

            if (!manager.StartStream())
            {
                Host.SetError(Name + "との通信確立に失敗しました。");
                log.Error("setup callback Failed");
                return "通信確立に失敗しました。";
            }
            manager.Request(0);

            log.Debug("End");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            if(manager != null)
            {
                manager.Stop();
                logoff();
            }
            Debug.WriteLine("Stoped");
        }


  #if !DEMO

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
          DateTime intime = DateTime.Now;
            log.Debug("Start");
            //rate = base.GetNewerPrice(symbol, side, rate, ref extra);
            if (_dummy)
            {
                _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = rate;
                info.Lots = lots;
                _result.Contracts.Add(info);
                return _result;
            }
            string smb = symbol;
            if (!symbol.Contains("/"))
            {
                smb = symbol.Substring(0, 3) + "/" + symbol.Substring(3, 3);
            }
            _result = null;
            if (type == MARKET)
            {
                JObject json = new JObject();
                json.Add("isCloseOrder", "false");
                json.Add("productId", "SPOT_" + smb);
                json.Add("orderAmount", (lots * 10000).ToString());
                json.Add("buySellType", (side  == BUY) ? "3" :"1");
                json.Add("priceId", extra + ((side== BUY) ? "A" :"B"));
                json.Add("orderPrice", rate.ToString());
                json.Add("isNettingOrder", "true");
                json.Add("nettingOrder", "lifo");
                json.Add("useOCOProfittakeOrder", "false");
                json.Add("profittakePriceWide", "200");
                json.Add("useOCOLosscutOrder", "false");
                json.Add("losscutPriceWide", "200");
                json.Add("expirationType", "2");
                int x = (side == SELL) ? _rand.Next(_baseX, _baseX + 100) : _rand.Next(_baseX + 250, _baseX + 350);
                int y = _rand.Next(_baseY, _baseY + 40);
                json.Add("inputX", x.ToString());
                json.Add("inputY", y.ToString());
                json.Add("slippage", slip.ToString());
                json.Add("secureKey", secureKey);

                int id= manager.AddEventMessage("closeOcoStreamingOrder", json);
                manager.Request(id);
            }
            else
            {
            }
            if(_result == null)
            {
                _orevent.Reset();
                int count = 0;
                while (count++ < 6)
                {
                    _orevent.Reset();
                    _orevent.WaitOne(15000);
                    if (manager.responed)
                    {
                        break;
                    }
                }
            }
            manager._requested = false;

            if (_result == null)
            {
                log.Error("Result None");
                Debug.WriteLine("Result None");
                _result = new OrderResult();
                _result.Status = OrderResult.STAUS_ERROR;
                _result.Error = new List<ErrorInfo>();
                _result.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));
                int id = _symbolToId[symbol];
                //_sides.Clear();
                //_sides.Add(id, side);

            }
            else if (_result.Status == OrderResult.STAUS_OK)
            {
                //_lots.Clear();
               // _sides.Clear();
               // int id = _symbolToId[symbol];
               // _lots.Add(id, _result.Contracts[0].Lots);
               // _sides.Add(id, side);
            }
            return _result;
        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryCancelLimitOrder(string ordernum)
        {
            return null;
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryAllCloseOrder(string symbol, int lots, int side, decimal bidrate, decimal askrate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
            int sid = _symbolToId[symbol];
            //int lot = 0;
            if (_demo)
            {
                _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = (side == BUY) ? bidrate : askrate;
                info.Lots = lots;
                _result.Contracts.Add(info);
                return _result;
            }
            //_lots.TryGetValue(sid, out lot);
            //int side = 0;
            //_sides.TryGetValue(sid, out side);
            if (!symbol.Contains("/"))
            {
                symbol = symbol.Substring(0, 3) + "/" + symbol.Substring(3, 3);
            }
            _result = null;

            if (_closeall || slip ==99)
            {
                JObject json = new JObject();
                json.Add("productId", "SPOT_" + symbol);
                json.Add("buySellType", (side == BUY) ? "3" : "1");
                json.Add("isNettingOrder", true);
                json.Add("beforeInputX", _rand.Next(2, 800));
                json.Add("beforeInputY", _rand.Next(2, 380));
                json.Add("slippage", slip.ToString());
                json.Add("secureKey", secureKey);

                int id = manager.AddEventMessage("groupSettlementOrder.confirm", json);
                _resultbody = null;
                manager.RequestAck(id);
                if(_resultbody == null && _result == null)
                {
                    _orevent.Reset();
                    int count = 0;
                    while (count++ < 6)
                    {
                        _orevent.Reset();
                        _orevent.WaitOne(15000);
                        if (manager.responed)
                        {
                            break;
                        }
                    }

                }
                manager._requested = false;

                if (_resultbody == null)
                {
                    if (_result == null)
                    {
                        log.Error("Result None");
                        Debug.WriteLine("Result None");
                        _result = new OrderResult();
                        _result.Status = OrderResult.STAUS_ERROR;
                        _result.Error = new List<ErrorInfo>();
                        _result.Error.Add(ConvertToErrorInfo("88888 建玉を確認できませんでした。"));
                        //_lots.Clear();
                        //_sides.Clear();
                    }
                    return _result;

                }
                else 
                {
                    _result = null;
                    //int lots = _resultbody.SelectToken("")
                    json = new JObject();
                    json.Add("productId", "SPOT_" + symbol);
                    json.Add("buySellType", (side == BUY) ? "3" : "1");
                    json.Add("isNettingOrder", true);
                    json.Add("inputX", _rand.Next(2, 800));
                    json.Add("inputY", _rand.Next(2, 380));
                    json.Add("beforeInputX", _rand.Next(2, 800));
                    json.Add("beforeInputY", _rand.Next(2, 380));
                    if (side == BUY)
                    {
                        json.Add("sellPosition", "-");
                        json.Add("buyPosition", (allcloselot * 10000).ToString());
                    }
                    else
                    {
                        json.Add("sellPosition", (allcloselot * 10000).ToString());
                        json.Add("buyPosition", "-");
                    }
                    json.Add("plInfo", _resultbody);
                    json.Add("secureKey", secureKey);

                    id = manager.AddEventMessage("groupSettlementOrder.order", json);
                    manager.Request(id);


                }
            }
            else
            {
                decimal rate = (side == BUY) ? bidrate : askrate;
                //decimal rate = base.GetNewerPrice(symbol, (side == BUY) ? SELL : BUY, (side == BUY) ? bidrate : askrate, ref extra);
                JObject json = new JObject();
                json.Add("isCloseOrder", "false");
                json.Add("productId", "SPOT_" + symbol);
                json.Add("orderAmount", (lots * 10000).ToString());
                json.Add("buySellType", (side == BUY) ? "1" : "3");
                json.Add("priceId", extra + ((side == BUY) ? "B" : "A"));
                json.Add("orderPrice", rate.ToString());//(side == BUY) ? bidrate.ToString() : askrate.ToString());
                json.Add("isNettingOrder", "true");
                json.Add("nettingOrder", "lifo");
                json.Add("useOCOProfittakeOrder", "false");
                json.Add("profittakePriceWide", "200");
                json.Add("useOCOLosscutOrder", "false");
                json.Add("losscutPriceWide", "200");
                json.Add("expirationType", "2");
                int x = (side == BUY) ? _rand.Next(_baseX, _baseX + 100) : _rand.Next(_baseX + 250, _baseX + 350);
                int y = _rand.Next(_baseY, _baseY + 40);
                json.Add("inputX", x.ToString());
                json.Add("inputY", y.ToString());
                json.Add("slippage", slip.ToString());
                json.Add("secureKey", secureKey);

                int id = manager.AddEventMessage("closeOcoStreamingOrder", json);
                manager.Request(id);
            }
            if (_result == null)
            {
                _orevent.Reset();
                _orevent.WaitOne(10000);
            }
            manager._requested = false;

            if (_result == null)
            {
                log.Error("Result None2");
                Debug.WriteLine("Result None");
                /*_result = new OrderResult();
                _result.Status = OrderResult.STAUS_ERROR;
                _result.Error = new List<ErrorInfo>();
                _result.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));
                allcloselot = lots;    */
                //_lots.Clear();
                //_sides.Clear();

            }
            else if(_result.Status ==  OrderResult.STAUS_OK)
            {
                /*if(lots != 0)
                {
                    lot -= _result.Contracts[0].Lots;
                    if(lot <= 0)
                    {
                        _lots.Clear();
                        _sides.Clear();
                    }
                }*/
            }
            return _result;
        }
#endif
        public void OnOrderResult(OrderResult or)
        {
            log.Debug("Start");
            _result = or;
            _orevent.Set();
            manager._requested = false;
        }

        public void OnResultBody(JToken body)
        {
            log.Debug("Start");
            _resultbody = body;
            _orevent.Set();
            manager._requested = false;
        }

        // 信頼できないSSL証明書を「問題なし」にするメソッド
        private bool OnRemoteCertificateValidationCallback(
            Object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            return true;  // 「SSL証明書の使用は問題なし」と示す
        }

        public string login(string id, string pass)
        {
            log.Debug("Start");

            if(id == null)
            {
                id = _id;
                pass = _password;
            }
            else
            {
                _id = id;
                _password = pass;
            }

            if (cookies != null)
            {
                logoff();
            }
            cookies = new CookieContainer();
            bool logined = false;

            try
            {
                 //login 
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/login" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/login");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["loginId"] = id;
                dic["password"] = pass;
                dic["loginByAccountId"] = "false";
                dic["loginType"] = "0";
                secureKey = id;

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (_demo) ? "_demo-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/direct/login" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/direct/login";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                string location = "";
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
                        text = text.Substring(text.IndexOf("redirectUrl"));
                        text = text.Substring(text.IndexOf("\"") + 1);
                        location = text.Substring(0, text.IndexOf("\""));
                    }
                }



                req = (HttpWebRequest)WebRequest.Create(location);
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, sdch, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (_demo) ? "_demo-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/ssoLogin" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/ssoLogin";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {

                    string url = (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/";
                    CookieCollection cc = cookies.GetCookies(new Uri(url));
                    foreach (System.Net.Cookie cookie in cc)
                    {
                        string cn = (_demo) ? "JSESSIONID" : "JSESSIONID";
                        if (cookie.Name == cn)
                        {
                            logined = true;
                            jsessionid = cookie.Value;
                            log.Debug("Found JSESSIONID:" + cookie.Value);
                            _location = location;

                            break;
                        }
                    }
                    log.Debug("res:" + res.StatusDescription);
                    //Dictionary<string, string> appinfo =null;
                    using (Stream sr = res.GetResponseStream())
                    {
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(sr);

                        /*foreach (HtmlNode node in doc.DocumentNode.Descendants().Where(n => n.Name == "script"))
                        {
                            if (node.InnerText.IndexOf("window.raise.appInfo") >= 0)
                            {
                                string api = node.InnerText.Substring(node.InnerText.IndexOf("window.raise.appInfo"));
                                api = api.Substring(api.IndexOf("secureKey"));
                                api = api.Substring(api.IndexOf(':'));
                                api = api.Substring(api.IndexOf('"') + 1);
                                secureKey = api.Substring(0, api.IndexOf('"'));
                                break;

                            }
                        } */
                    } 
                    //if(appinfo != null)
                    //{
                     //   appinfo.TryGetValue("secureKey", out secureKey);
                    //}

                }


            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                return e.Message;
            }
            log.Debug("End");
             return (logined) ? null : "MISS";



        }

        public bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/logout" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/logout");
                    req.Method = "GET";


                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.Host = (_demo) ? "live-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                    req.CookieContainer = cookies;

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Info("Log offed");
                    }
                }
                catch (Exception e)
                {
                    log.Error("LOg off error:" + e.Message);
                    return false;
                }
                cookies = null;
            }

            return true;
        }
        private ErrorInfo ConvertToErrorInfo(string message)
        {
            ErrorInfo info = new ErrorInfo();
            string[] items = message.Split(' ');
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(items[0], out code);
            info.Code = code;
            info.Message = items[1];
            return info;
        }

        public static IReadOnlyDictionary<string, string> ParseQueryString(Uri uri)
        {
            Regex _regex = new Regex(@"[?|&]([\w\.]+)=([^?|^&]+)");
            Match match = _regex.Match(uri.PathAndQuery);
            Dictionary<string, string> paramaters = new Dictionary<string, string>();
            while (match.Success)
            {
                paramaters.Add(match.Groups[1].Value, match.Groups[2].Value);
                match = match.NextMatch();
            }
            return paramaters;
        }
    }
}
