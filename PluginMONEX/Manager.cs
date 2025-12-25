using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Specialized;
using System.Threading;
using System.Net.Cache;
using System.Text.RegularExpressions;
using System.Globalization;

namespace PluginMONEX
{
    public class Packet
    {
        public string id { get; set; }
        public string type { get; set; }
        public string data { get; set; }
        public string name { get; set; }
        public JToken[] args { get; set; }
        public string ack { get; set; }
        public string ackId { get; set; }
        public string reason { get; set; }
        public string advice { get; set; }
        public string qs { get; set; }

    }
    public class SocketIOHandshake
    {
        public string SID { get; set; }
        public int HeartbeatTimeout { get; set; }
        public string ErrorMessage { get; set; }
        public bool HadError
        {
            get { return !string.IsNullOrWhiteSpace(this.ErrorMessage); }

        }
        /// <summary>
        /// The HearbeatInterval will be approximately 20% faster than the Socket.IO service indicated was required
        /// </summary>
        public TimeSpan HeartbeatInterval
        {
            get
            {
                return new TimeSpan(0, 0, HeartbeatTimeout);
            }
        }
        public int ConnectionTimeout { get; set; }
        public List<string> Transports = new List<string>();

        public NameValueCollection Headers;

        public SocketIOHandshake()
        {
            this.Headers = new NameValueCollection();
        }
        public SocketIOHandshake(NameValueCollection headers)
        {
            if (headers == null)
                this.Headers = new NameValueCollection();
            else
                this.Headers = headers;
        }

        public void ResetConnection()
        {
            this.SID = string.Empty;
            this.ErrorMessage = string.Empty;
        }
        /// <summary>
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public void UpdateFromSocketIOResponse(string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                this.ErrorMessage = string.Empty;
                string[] items = value.Split(new char[] { ':' });
                if (items.Count() == 4)
                {
                    int hb = 0;
                    int ct = 0;
                    this.SID = items[0];

                    if (int.TryParse(items[1], out hb))
                    {
                        var pct = (int)(hb * .75);  // setup client time to occur 25% faster than needed
                        this.HeartbeatTimeout = pct;
                    }
                    if (int.TryParse(items[2], out ct))
                        this.ConnectionTimeout = ct;
                    this.Transports.AddRange(items[3].Split(new char[] { ',' }));
                }
            }
        }
    }

    public class JsonEncodedEventMessage
    {
        [JsonProperty(PropertyName = "name")]
        public string Name { get; set; }

        [JsonProperty(PropertyName = "args")]
        public dynamic[] Args { get; set; }

        public JsonEncodedEventMessage()
        {
        }

        public JsonEncodedEventMessage(string name, object payload) : this(name, new[] { payload })
        {

        }

        public JsonEncodedEventMessage(string name, object[] payloads)
        {
            this.Name = name;
            this.Args = payloads;
        }

        public T GetFirstArgAs<T>()
        {
            try
            {
                var firstArg = this.Args.FirstOrDefault();
                if (firstArg != null)
                    return JsonConvert.DeserializeObject<T>(firstArg.ToString());
            }
#pragma warning disable CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            catch (Exception ex)
#pragma warning restore CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            {
                // add error logging here
                throw;
            }
            return default(T);
        }
        public IEnumerable<T> GetArgsAs<T>()
        {
            List<T> items = new List<T>();
            foreach (var i in this.Args)
            {
                items.Add(JsonConvert.DeserializeObject<T>(i.ToString(Formatting.None)));
            }
            return items.AsEnumerable();
        }

        public string ToJsonString()
        {
            string msg =  JsonConvert.SerializeObject(this, Formatting.None);
            return msg;
        }

        public static JsonEncodedEventMessage Deserialize(string jsonString)
        {
            JsonEncodedEventMessage msg = null;
            try
            {
                msg = JsonConvert.DeserializeObject<JsonEncodedEventMessage>(jsonString);
            }
#pragma warning disable CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            catch (Exception ex)
#pragma warning restore CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            {
            }
            return msg;
        }
    }

    public class Manager //: PluginBase.CBase
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);
        public static HashSet<int> _symbolids = new HashSet<int>();
        private int requestAackId;
        public bool responed = false;
        private string _location;
        public bool _requested;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"ORDER_EXPIRED",  OrderResult.ERROR_SLIPPED},
            {"SA-12617",  OrderResult.ERROR_SHORTAGE},
            {"1227",  OrderResult.ERROR_CONCURRENT},
            {"SA-17001",  OrderResult.ERROR_REJECTED},
            {"position.settled", OrderResult.ERROR_NOPOSISION }
       };

        public enum SocketIOMessageTypes
        {
            Disconnect = 0, //Signals disconnection. If no endpoint is specified, disconnects the entire socket.
            Connect = 1,    // Only used for multiple sockets. Signals a connection to the endpoint. Once the server receives it, it's echoed back to the client.
            Heartbeat = 2,
            Message = 3, // A regular message
            JSONMessage = 4, // A JSON message
            Event = 5, // An event is like a JSON message, but has mandatory name and args fields.
            ACK = 6,  //An acknowledgment contains the message id as the message data. If a + sign follows the message id, it's treated as an event message packet.
            Error = 7, // Error
            Noop = 8 // No operation
        }
        private string[] reasons = {
            "transport not supported"
            , "client not handshaken"
            , "unauthorized"
        };
        private  int _akid = 0;
        private  int NextAckID
        {
            get
            {
                _akid+=_main._rand.Next(1,3);
                if (_akid < 0)
                    _akid = 0;
                return _akid;
            }
        }

        protected Uri uri;
        protected string handshakedUrl;
        public SocketIOHandshake HandShake { get; private set; }

        private IHost _host;
        private string _jsessionid = null;
        private CookieContainer _cookies;
        private string _secureKey = null;
        private List<string> outboundQueue;
        private bool stop = false;
        private bool _demo = false;
        private Main _main;
        private int execId = 0;
        private List<string> _symbols;
        private System.Threading.Timer heartbeatTimer;
        private bool busyrequest = false;
       // private int _brokerid;

        public Manager(IHost h, Main main, string jsid, string location, CookieContainer cookies, string secureKey, bool dm)
        {
            log.Debug("Start");
            _host = h;
           // _brokerid = id;
            _jsessionid = jsid;
            _cookies = cookies;
            _secureKey = secureKey;
            outboundQueue = new List<string>();
            stop = false;
            _demo = dm;
            _main = main;
            _location = location;
            _requested = false;
            log.Debug("End");
        }

        public void SetupEvents(List<string>symbols)
        {

            log.Debug("Start");
            _symbols = symbols;
            AddEventMessage("subscribe", createBody((JToken)"reload"));


            AddEventMessage("subscribe", (JToken)"execution");
            AddEventMessage("subscribe", (JToken)"order");
            AddEventMessage("subscribe", (JToken)"delivery");
            AddEventMessage("subscribe", (JToken)"notification");
            AddEventMessage("subscribe", (JToken)"contract");

            //AddEventMessage("subscribe", createBody((JToken)"price.USD/JPY"));
            foreach(string symbol in symbols)
            {
                string s = symbol;
                if (!s.Contains("/"))
                {
                    s = symbol.Substring(0, 3) + "/" + symbol.Substring(3, 3);
                }
                AddEventMessage("subscribe", (JToken)("price."+ s));
            }
        }


 
        public void SetUri(string url, NameValueCollection headers)
        {
            log.Debug("Start");
            this.uri = new Uri(url);

            this.HandShake = new SocketIOHandshake(headers);

        }
        /// <summary>
        /// Initiate the connection with Socket.IO service
        /// </summary>
        public bool StartStream()
        {
            log.Debug("Start");
            try
            {
                this.requestHandshake(uri);// perform an initial HTTP request as a new, non-handshaken connection

                if (string.IsNullOrWhiteSpace(this.HandShake.SID) || this.HandShake.HadError)
                {
                    return false;
                }
                else
                {

                    Task.Run(() =>
                    {
                        _main.StartPriceQueue(_host);
                        while (!stop)
                        {
                            try
                            {

                                string url2 = string.Format("{0}xhr-streaming/{1}?clientType=pc&t={2}", handshakedUrl, this.HandShake.SID, CBase.GetCurrentMilli());
                                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url2);// (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/home" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/home");
                                req.Method = "GET";
                                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                                req.KeepAlive = true;
                                WebHeaderCollection col = req.Headers;
                                col.Add("Accept-Encoding", "gzip, deflate, br");
                                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                                col.Add("Upgrade-Insecure-Requests", "1");
                                col.Add("Pragma", "no-cache");
                                req.Host = (_demo) ? "_demo-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                                req.Referer = _location;// (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/ssoLogin" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/ssoLogin";
                                req.CookieContainer = _cookies;
                                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                                {
                                    using (StreamReader reader = new StreamReader(res.GetResponseStream()))
                                    {
                                        while (!reader.EndOfStream && !stop)
                                        {
                                            //string line = reader.ReadLine();
                                            //Task.Run(() => Dispath(line));
                                            string data = reader.ReadLine();
                                            if (data[0] == 65533)
                                            {
                                                string[] data2 = data.Split(data[0]);
                                                foreach(string d in data2)
                                                {
                                                    if (d.Length>6 && d[1] == 58)
                                                    {
                                                        Dispath(d);
                                                    }
                                                    Console.WriteLine("*"+DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss.fff - " + d));
                                                }

                                            }
                                            else
                                            {
                                                if (data[0] >= '0' && data[0] <= '9')
                                                {
                                                    Dispath(data);
                                                }
                                                /*else
                                                {
                                                    for (int i = 0; i < data.Length; i++)
                                                    {
                                                        Console.Write((int)data[i] + ",");
                                                    }
                                                    Console.Write("\n");
                                                } */
                                            }
                                            //Console.WriteLine(DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss.fff - " + data));
                                        }
                                    }

                                }
                            }
                            catch (Exception e)
                            {
                                log.Error("Streaming error & restart:" + e.Message);
                                //_host.SetErrorAndRestart(_main.Name+"の接続が切れました", 60);
                                _main.Status = CBase.STATUS_DISCONNECTED;
                                //_main.logoff();
                                /*Thread.Sleep(1000);
                                _main.login(null, null);
                                SetupEvents(_symbols);
                                Request(0);
                                StartStream();*/
                                break;
                            }

                        }

                    });

                }


            }
#pragma warning disable CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            catch (Exception ex)
#pragma warning restore CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            {
                return false;
            }
            return true;
        }

        public void Stop()
        {
            log.Debug("Start");
            _main.EndPriceQueue();
            stop = true;
            if(heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
                heartbeatTimer = null;
            }
            Thread.Sleep(1000);
            busyrequest = false;
        }

        public void RequestAck(int id)
        {
            requestAackId = id;
            Request(id);
        }

        public void Request(int id)
        {
            log.Debug("Start");
            if (id == 0)
            {
                Thread.Sleep(100);
                heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 30 * 1000, 30*60*1000);

            }
            responed = false;
            busyrequest = true;
            _requested = true;
            try
            {
                //data request
                string url = string.Format("{0}xhr-streaming/{1}?clientType=pc&t={2}", handshakedUrl, this.HandShake.SID, CBase.GetCurrentMilli());
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);//
                req.Method = "POST";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

                WebHeaderCollection col2 = req.Headers;
                col2.Add("Accept-Encoding", "gzip, deflate, br");
                col2.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.ContentType = "text/plain;charset=UTF-8";
                req.Host = (_demo) ? "_demo-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = _location;// (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/home" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/home";
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.CookieContainer = _cookies;
                string msgStrings = "";

                if (id== 0)
                {
                    char sc = '\ufffd';
                    foreach (string msg in this.outboundQueue)
                    {
                        msgStrings += sc + msg.Length.ToString() + sc + msg;
                    }
                    msgStrings += sc + "3" + sc + "1::";
                }
                else
                {
                    foreach (string msg in this.outboundQueue)
                    {
                        msgStrings +=  msg;
                    }
                    execId = id;
                    Console.WriteLine("execid:" + execId);

                }
                //Console.WriteLine(msgStrings);
                byte[] data = Encoding.UTF8.GetBytes(msgStrings);
                req.ContentLength = data.Length;
                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                   log.Debug("request:" + res.ToString());
                }

                outboundQueue.Clear();
            }catch(Exception e)
            {
                log.Error("Request error:" + e.Message);
                _requested = false;
                if (e.Message.IndexOf("使用不可能") > 0)
                {
                    OrderResult or = new OrderResult();
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    ErrorInfo info = new ErrorInfo();
                    info.Code = OrderResult.ERROR_DISCONNECTED;
                    info.Message = "接続が切れました";
                    or.Error.Add(info);
                    responed = true;
                    busyrequest = false;
                    _main.OnOrderResult(or);
                    return;
                }
            }
            responed = true;
            busyrequest = false;

        }

        public void RequestMessage(string message)
        {
            log.Debug("Start");
            //data request
            string url = string.Format("{0}xhr-streaming/{1}?clientType=pc&t={2}", handshakedUrl, this.HandShake.SID, CBase.GetCurrentMilli());
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);//
            req.Method = "POST";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            WebHeaderCollection col2 = req.Headers;
            col2.Add("Accept-Encoding", "gzip, deflate, br");
            col2.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            req.ContentType = "text/plain;charset=UTF-8";
            req.Host = (_demo) ? "_demo-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
            req.Referer = _location;// (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/home" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/home";
            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.CookieContainer = _cookies;

            int count = 600;
            while (busyrequest && count-- > 0)
            {
                Thread.Sleep(100);
            }
            byte[] data = Encoding.UTF8.GetBytes(message);
            req.ContentLength = data.Length;
            using (Stream reqStream = req.GetRequestStream())
                reqStream.Write(data, 0, data.Length);

            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
            {
                log.Debug("request res:" + res.ToString());
            }

        }

        private void Dispath(string data)
        {
            string regexp = @"([^:]+):([0-9]+)?(\+)?:([^:]+)?:?([\s\S]*)?";

            try
            {
                Packet packet = new Packet();
                Match pieces = Regex.Match(data, regexp);

                if (pieces.Length == 0) return;

                string id = pieces.Groups[2].Value;
                string dt = pieces.Groups[5].Value;
                packet.type = pieces.Groups[1].Value;
                // whether we need to acknowledge the packet
                if (id != "")
                {
                    packet.id = id;
                    if (pieces.Groups[3].Value != "")
                        packet.ack = "data";
                    else
                        packet.ack = "true";
                }
                if (_requested)
                {
                    log.Info("//" + data);
                }
                // handle different packet types
                switch (packet.type)
                {
                    case "7":// 'error':
                        string[] pi = dt.Split('+');
                        packet.reason = reasons[int.Parse(pi[0])];
                        packet.advice = "recconect";
                        break;

                    case "3":// 'message':
                        packet.data = dt;
                        break;

                    case "5":// 'event':
                        try
                        {
                            JObject opts = JObject.Parse(dt);
                            packet.name = opts.SelectToken("name").ToString();

                            packet.args = opts.SelectToken("args").ToArray();
                            string notify = packet.args[0].SelectToken("meta").SelectToken("notificationType").ToString();
                            if (notify == "PRICE")
                            {
                                onPrice(packet.args[0]);
                            }
                            else if (notify == "EXECUTION")
                            {
                                onOrderResult(packet.args[0]);
                            }
                            else if(packet.name == "order")
                            {
                                Console.WriteLine(notify);
                                log.Error(notify);
                                OrderResult or = new OrderResult();
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo(notify, "注文できませんでした"));
                                _main.OnOrderResult(or);
                            }
                        }
                        catch (Exception) { }

                        break;

                    case "4":// 'json':
                        try
                        {
                            packet.data = JObject.Parse(dt).ToString();
                        }
                        catch (Exception) { }
                        break;

                    case "1":// 'connect':
                        packet.qs = dt;
                        break;

                    case "6":// 'ack':
                        Match p = Regex.Match(dt, @"^([0-9]+)(\+)?(.*)");
                        if (p != null)
                        {
                            packet.ackId = p.Groups[1].Value;
                            packet.args = null;

                            if (p.Groups[3].Value != "")
                            {
                                try
                                {
                                    packet.args = JToken.Parse(p.Groups[3].Value).ToArray();
                                    Console.WriteLine(packet.args[0].ToString());
                                    if(packet.args[0].SelectToken("meta").SelectToken("status").ToString() != "OK")
                                    {
                                        log.Debug("Start");
                                        JToken[] tokens = packet.args[0].SelectToken("body").ToArray();
                                        string message = "エラー";
                                        string code = "999";
                                        if (tokens != null)
                                        {
                                            message = tokens[0].SelectToken("errorMessage").ToString();
                                            code = tokens[0].SelectToken("errorCode").ToString();
                                        }
                                        else
                                        {
                                            JToken token = packet.args[0].SelectToken("body");
                                            if (token != null)
                                            {
                                                message = token.SelectToken("errorMessage").ToString();
                                                code = token.SelectToken("errorCode").ToString();
                                            }
                                        }
                                        if (execId != 0)
                                        {
                                            Console.WriteLine("message:" + message);
                                            log.Error("message:" + message);
                                            OrderResult or = new OrderResult();
                                            or.Status = OrderResult.STAUS_ERROR;
                                            or.Error = new List<ErrorInfo>();
                                            or.Error.Add(ConvertToErrorInfo(code, message));
                                            _main.OnOrderResult(or);

                                        }
                                        else
                                        {
                                            log.Error(string.Format("return error:{0}({1})", message, code));
                                        }
                                    }
                                    else if (requestAackId == int.Parse(packet.ackId))
                                    {
                                        _main.OnResultBody(packet.args[0].SelectToken("body"));
                                    }
                                    //Console.WriteLine(packet.args[0].ToString());
                                }
                                catch (Exception e) {
                                    log.Error("ack error:" + e.Message);
                                }
                            }
                            else
                            {
                                Console.WriteLine(dt);
                            }
                        }
                        requestAackId = 0;
                        break;

                    case "0":// 'disconnect':
                    case "2":// 'heartbeat':
                        break;
                }
            }catch(Exception e)
            {
                log.Error("Dispatch error:" + e.Message);
            }

        }

        private void onPrice(JToken data)
        {
            //_main.EnquePriceInfo(PriceDecompress.convert(data.SelectToken("body").ToString()));
            PriceInfo info = PriceDecompress.convert(data.SelectToken("body").ToString());

            Task.Run(() =>
            {
                _host.UpdateRates(_main._brokerid, info.symbol, info.bid, info.ask, info.priceId);
            });
        }

        private void onOrderResult(JToken data)
        {
            log.Debug("Start");
            //Console.WriteLine(data.ToString());
            OrderResult result = new OrderResult();

            JToken body = data.SelectToken("body");
            JToken fxexe = body.SelectToken("FxCExecution");


            result.Date = DateTime.ParseExact(
                             fxexe.SelectToken("executionDatetimeTimestamp").ToString(),
                             "yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            result.OrderNum = fxexe.SelectToken("CExecutionId").ToString();
            result.Contracts = new List<ContractInfo>();
            ContractInfo info = new ContractInfo();
            info.Rate = decimal.Parse(fxexe.SelectToken("executionPrice").ToString());
            info.Lots = int.Parse(fxexe.SelectToken("executionAmount").ToString()) /10000;
            result.Contracts.Add(info);
            _main.OnOrderResult(result);
        }

        protected void requestHandshake(Uri uri)
        {
            log.Debug("Start");
            string value = string.Empty;
            string errorText = string.Empty;

            using (WebClient client = new WebClient())
            {
                try
                {
                    if (this.HandShake.Headers.Count > 0)
                        client.Headers.Add(this.HandShake.Headers);
                    handshakedUrl = string.Format("{0}://{1}:{2}{3}", uri.Scheme, uri.Host, uri.Port, uri.LocalPath);
                    value = client.DownloadString(string.Format("{0}{1}", handshakedUrl, uri.Query)); // #5 tkiley: The uri.Query is available in socket.io's handshakeData object during authorization
                                                                                                      // 13052140081337757257:15:25:websocket,htmlfile,xhr-polling,jsonp-polling
                    if (string.IsNullOrEmpty(value))
                        errorText = "Did not receive handshake from server";
                }
                catch (WebException webEx)
                {
                    switch (webEx.Status)
                    {
                        case WebExceptionStatus.ConnectFailure:
                            errorText = string.Format("Unable to contact the server: {0}", webEx.Status);
                            break;
                        case WebExceptionStatus.NameResolutionFailure:
                            errorText = string.Format("Unable to resolve address: {0}", webEx.Status);
                            break;
                        case WebExceptionStatus.ProtocolError:
                            var resp = webEx.Response as HttpWebResponse;//((System.Net.HttpWebResponse)(webEx.Response))
                            if (resp != null)
                            {
                                switch (resp.StatusCode)
                                {
                                    case HttpStatusCode.Forbidden:
                                        errorText = "Socket.IO Handshake Authorization failed";
                                        break;
                                    default:
                                        errorText = string.Format("Handshake response status code: {0}", resp.StatusCode);
                                        break;
                                }
                            }
                            else
                                errorText = string.Format("Error getting handshake from Socket.IO host instance: {0}", webEx.Message);
                            break;
                        default:
                            errorText = string.Format("Handshake threw an exception...{0}", webEx.Message);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    errorText = string.Format("Error getting handshake from Socket.IO host instance: {0}", ex.Message);
                    //this.OnErrorEvent(this, new ErrorEventArgs(errMsg));
                }
            }
            if (string.IsNullOrEmpty(errorText))
                this.HandShake.UpdateFromSocketIOResponse(value);
            else
                this.HandShake.ErrorMessage = errorText;
        }



        public int AddEventMessage(string eventName, JToken jtoken)
        {

            JsonEncodedEventMessage json = new JsonEncodedEventMessage(eventName, createBody(jtoken));
            int id = NextAckID;
            outboundQueue.Add(string.Format("5:{0}+::{1}", id, json.ToJsonString()));
            return id;
        }

        private JObject createBody(JToken x)
        {

            JObject jo = new JObject();
            jo.Add("meta", new JObject());
            jo.Add("body", x);

            return jo;
        }

        private ErrorInfo ConvertToErrorInfo(string cd, string message)
        {
            log.Info("ConvertToError:"+cd+"," + message);
            ErrorInfo info = new ErrorInfo();
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(cd, out code);
            info.Code = code;
            info.Message = message;
            return info;
        }

        private void heartbeatProc(object obj)
        {
            try
            {
                JObject js = new JObject();
                js.Add("secureKey", _secureKey);

                JsonEncodedEventMessage json = new JsonEncodedEventMessage("keepAlive", createBody(js));
                int id = NextAckID;
                RequestMessage(string.Format("5:{0}+::{1}", id, json.ToJsonString()));
                Console.WriteLine("Heart beated");
            }
            catch (Exception e)
            {
                log.Error("HeartBeat off error:" + e.Message);
                //_host.SetErrorAndRestart(_main.Name + "の接続が切れました", 60);
                _main.Status = CBase.STATUS_DISCONNECTED;
            }
        }

    }
}
