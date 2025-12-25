using PluginBase;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Encodings;
using Org.BouncyCastle.Crypto.Engines;
using System.Net.Cache;

namespace PluginFXTFGX
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public const string _siteKey = "6LfWJvgaAAAAAJ0b0q_OKcydTALjxcb2uZaNELAC";
        public const string _agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/108.0.0.0 Safari/537.36 Edg/108.0.1462.76";
        public const string _appver = "1.2.14";

        public Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public  Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        public Dictionary<int, int> _idToPoint = new Dictionary<int, int>();
        private OrderResult _result;
        private Quote quote = null;


        public string _token;
        public string _token_ws;
        public string _passwordToken;
        public string _sid;
        public int _tickPort;
        public int _tradePort;
        public int _exp;
        public int _accountId;
        public string _accountCd;
        new public List<string> _symbols;
        private ManualResetEvent _orevent = new ManualResetEvent(false);


        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"9999",  OrderResult.ERROR_OVERTIME},
            {"5555",  OrderResult.ERROR_DISCONNECTED},
            {"69",  OrderResult.ERROR_SHORTAGE},
            {"1227",  OrderResult.ERROR_CONCURRENT},
            {"1217",  OrderResult.ERROR_REJECTED},
            {"0000",  OrderResult.ERROR_NOPOSISION_ONMORETRY},
            {"1111",  OrderResult.ERROR_NOPOSISION},
        };
        public Main()
        {

           ConcurrentTime = 3000;
            RejectedWaitTime = 1000;
        }
        override
        public string Name
        {
            get
            {
                return "FXTF GX";
            }
        }
        override
        public string Prefix
        {
            get
            {
                return "FXTFGX";
            }
        }

        override
        public int VirtualWaitTime
        {
            get
            {
                return 1000;
            }
        }
        override
        public int SlipDigit
        {
            get
            {
                return -1;
            }
        }
        override
        public int QuoterId
        {
            get
            {
                return Brokers.FXTFGX | Brokers.OTHER;
            }
        }
        override
        public int HasOption
        {
            get
            {
                return OPTION_DEMO;
            }
        }
        public bool Tradable { get { return false; } }
        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            //_lots.Clear();
            //_sides.Clear();
            _demo = dm;
            _dummy = dmy;
            _symbols=symbols;

            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");
            _demo = dm;
            _closeall = closeall;
            quote = new Quote(Host, ID, this);
            //heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 60000);
            //Host.AddInfoHistory(Name + "にログインしました。");



            log.Debug("End");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            if (quote != null)
            {
                quote.Stop();
            }
            quote = null;
            logoff();
            Debug.WriteLine("Stoped");
        }


        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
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
            _result = null;
            quote.SendOrder(symbol, lots, side, rate,"O");
            if (_result == null)
            {
                _orevent.Reset();
                _orevent.WaitOne(10000);
                if (_result == null)
                {
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    _result = new OrderResult();
                    _result.Status = OrderResult.STAUS_ERROR;
                    _result.Error = new List<ErrorInfo>();
                    _result.Error.Add(ConvertToErrorInfo("9999", "結果を取得できませんでした。"));
                }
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
            //rate = base.GetNewerPrice(symbol, side, rate, ref extra);
            if (_dummy)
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
            _result = null;
            quote.SendOrder(symbol, lots, side, (side == BUY) ? bidrate : askrate,"C", extra);
            if (_result == null)
            {
                _orevent.Reset();
                _orevent.WaitOne(10000);
                if (_result == null)
                {
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    _result = new OrderResult();
                    _result.Status = OrderResult.STAUS_ERROR;
                    _result.Error = new List<ErrorInfo>();
                    _result.Error.Add(ConvertToErrorInfo("9999", "結果を取得できませんでした。"));
                }
            }



            return _result;
        }


        public void OnOrderResult(JObject json)
        {
            log.Debug("Start");

            JToken data = json.SelectToken("data");
            JToken error = json.SelectToken("error");
            _result = new OrderResult();
            if (error !=null && error.ToString() != "")
            {
                
                _result.Status = OrderResult.STAUS_ERROR;
                _result.Error = new List<ErrorInfo>();
                string code = data.SelectToken("ordRejReason").ToString();
                _result.Error.Add(ConvertToErrorInfo(code ,error.ToString()));

            }
            else
            {
                
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo con = new ContractInfo();
                int id=data.SelectToken("symbol").ToObject<int>();
                int point = _idToPoint[id];
                string orderId= data.SelectToken("orderID").ToString() ;
#if DEBUG
                con.Lots = data.SelectToken("cumQty").ToObject<int>();
#else
                con.Lots = data.SelectToken("cumQty").ToObject <int>()/10;
#endif
                con.Rate = decimal.Parse(quote.addComma(data.SelectToken("price").ToString(), point));
                con.OrderId = orderId;
                _result.Contracts.Add(con);

            }


            _orevent.Set();

        }
        public void OnSetError(string code, string error)
        {
            log.Debug("Start");

            _result = new OrderResult();
            _result.Status = OrderResult.STAUS_ERROR;
            _result.Error = new List<ErrorInfo>();
            _result.Error.Add(ConvertToErrorInfo(code, error));

            _orevent.Set();

        }

        public string login(string id, string pass)
        {
            log.Debug("Start");

            if(id == null)
            {
                id = _userid;
                pass = _password;
            }
            else
            {
                _userid = id;
                _password = pass;
            }

            if (cookies != null)
            {
                logoff();
            }
            cookies = new CookieContainer();
            bool logined = false;
            string text = "";
            try
            {
  

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://gx-live.fxtrade.co.jp/");
                req.Method = "GET";

                req.Accept= "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                req.ContentType = "application/x-www-form-urlencoded";
                req.UserAgent = _agent;
                req.KeepAlive = true;
                WebHeaderCollection  col = req.Headers;
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("upgrade-insecure-requests", "1");
                col.Add("Accept-Encoding", "gzip, deflate, br");
                req.Host = "gx-live.fxtrade.co.jp";
                req.CookieContainer = cookies;

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    Debug.WriteLine("res:" + res.StatusDescription);

                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                            text = reader.ReadToEnd();
                    }
                }

                Thread.Sleep(1000);
                //login 
                reCapthcha rec = new reCapthcha(System.Threading.ThreadPriority.Lowest);
                rec.Run();
                rec.token = null;
                int count = 0;
                while (rec.token == null && count++ < 1000)
                {
                    Thread.Sleep(100);
                }
                if (rec.token == null)
                {
                    return "reCaptachaのトークンを取得できません";
                }
                string token = rec.token;
                rec.doClose();
                req = (HttpWebRequest)WebRequest.Create("https://gx-live.fxtrade.co.jp/mypage/login/auth");
                req.Method = "POST";
                string param = "";
                JObject json = new JObject();
                json.Add("username", _userid);
                json.Add("password", _password);
                json.Add("recaptchaToken", token);
                json.Add("recaptchaVersion", 3);
                json.Add("autoLogin", true);
                json.Add("platform", "GX_WebUI");
                json.Add("device", "PC");
                
                param = JsonConvert.SerializeObject(json, Formatting.None);
                byte[] data = Encoding.UTF8.GetBytes(param);

                req.ContentType = "application/json";
                req.Accept = "application/json, text/plain, */*";
                req.UserAgent = _agent;
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Origin", "https://gx-live.fxtrade.co.jp");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.Referer = "https://gx-live.fxtrade.co.jp/";
                req.Host = "gx-live.fxtrade.co.jp";;
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    Debug.WriteLine("res:" + res.StatusDescription);

                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                            text = reader.ReadToEnd();
                    }
                }

                JObject retjson = JObject.Parse(text);
                JToken code = retjson.SelectToken("code");
                if (code == null)
                {
                    return "不明のエラーです。";
                }
                if (code.ToString() != "ok")
                {
                    return "スマホで一度ログインしてからサイドログインしてください";
                }
                JToken result=retjson.SelectToken("result");
                _passwordToken = result.SelectToken("token").ToString();
                JToken loginOutput = result.SelectToken("loginOutput");
                _accountCd = loginOutput.SelectToken("customerInfo").SelectToken("customerNo").ToString();


                Dictionary<string, string> dic = new Dictionary<string, string>();
                dic["appId"] = "1";
                dic["loginname"] =_accountCd;
                dic["password"] = _passwordToken;
                dic["type"] = "1";
                dic["clientType"] = "webui_1.1.0";

                string sres = sendPost("https://gx-live.fxtrade.co.jp/8088/login/authLogin", dic);
                retjson = JObject.Parse(sres);
                code = retjson.SelectToken("code");
                if (code == null)
                {
                    return "不明のエラーです。";
                }
                if (code.ToString() != "ok")
                {
                    return $"({code.ToString()} {retjson.SelectToken("message").ToString()})";
                }

                result = retjson.SelectToken("result");
                _token = result.SelectToken("token").ToString();
                JToken claim = result.SelectToken("claim");
                JArray accs = claim.SelectToken("accs").ToObject<JArray>();
                _accountId = accs[0].SelectToken("aid").ToObject<int>();


                sres = sendPost($"https://gx-live.fxtrade.co.jp/8000/login?clientType=webui_1.1.0", null, _token);
                retjson = JObject.Parse(sres);
                code = retjson.SelectToken("token");
                
                if (code == null)
                {
                    return "不明のエラーです。";
                }
                _token_ws=code.ToString();
                _sid = retjson.SelectToken("sid").ToString();
                _tickPort= retjson.SelectToken("tickPort").ToObject<int>();
                _tradePort = retjson.SelectToken("tradePort").ToObject<int>();
                _exp = retjson.SelectToken("exp").ToObject<int>();
                //cookies = new CookieContainer();
                logined = true;

            }
            catch(System.Net.WebException ex)
            {
                HttpWebResponse res = (HttpWebResponse)ex.Response;
                {
                    using (Stream resStream = res.GetResponseStream())
                    {
                        Stream s2 = resStream;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(s2, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(s2, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                            text = reader.ReadToEnd();
                    }



                }
                log.Error("Log on error:" + ex.Message+"-"+text);

            }
            catch (Exception e)
            {
                log.Error("Log on error:" + e.Message);
                return e.Message;
            }
            log.Debug("End");
             return (logined) ? null : "MISS";



        }

        public bool logoff()
        {
            log.Debug("Start");
            Dictionary<string, string> dic = new Dictionary<string, string>();
            dic["token"] = _passwordToken;
            string sres = sendPost($"https://gx-live.fxtrade.co.jp/mypage/login/logout", dic );

            return true;
        }
        private ErrorInfo ConvertToErrorInfo(string scode, string message)
        {
            ErrorInfo info = new ErrorInfo();
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(scode, out code);
            info.Code = code;
            info.Message = message;
            return info;
        }

 
        private  string RsaEncryptWithPublic(string clearText
        , string publicKey)
        {
            string str64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(clearText));
            byte[] data = Convert.FromBase64String(str64);
            var bytesToEncrypt = Encoding.UTF8.GetBytes(str64);
            var encryptEngine = new Pkcs1Encoding(new RsaEngine());

            byte[] publicKeyBytes = Convert.FromBase64String(publicKey);

            AsymmetricKeyParameter asymmetricKeyParameter = PublicKeyFactory.CreateKey( publicKeyBytes);
                RsaKeyParameters rsaKeyParameters = (RsaKeyParameters)asymmetricKeyParameter;
            string hex = BitConverter.ToString(rsaKeyParameters.Modulus.ToByteArray()).Replace("-", string.Empty);

            encryptEngine.Init(true, asymmetricKeyParameter);

            var encrypted = Convert.ToBase64String(encryptEngine.ProcessBlock(bytesToEncrypt, 0, bytesToEncrypt.Length));
            return encrypted;

        }

  
        public string sendPost(string url, Dictionary<string, string> dic, string sdata=null)
        {
            string text = null;
            try
            {

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                req.Method = "POST";

                string param = "";
                if (sdata == null)
                {
                    foreach (string key in dic.Keys)
                        param += String.Format("{0}={1}&", key, dic[key]);

                }
                else
                {
                    param = sdata;
                }
                byte[] data = Encoding.ASCII.GetBytes(param);

                req.ContentType = "application/x-www-form-urlencoded;charset=UTF-8";
                req.Accept = "application/json, text/plain, */*";
                req.UserAgent = _agent;
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Origin", "https://gx-live.fxtrade.co.jp");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.Referer = "https://gx-live.fxtrade.co.jp/";
                req.Host = "gx-live.fxtrade.co.jp"; ;
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    {
                        Stream s2 = resStream;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(s2, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(s2, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("Shift-Jis")))
                            text = reader.ReadToEnd();
                    }
                }

            }
            catch (Exception e)
            {
                log.Error("HeartBeat off error1:" + e.Message);

            }
            return text;
        }


    }
}
