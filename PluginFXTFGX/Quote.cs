using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WebSocket4Net;

namespace PluginFXTFGX
{
    [DataContract]
    class DataStruct
    {

        [DataMember]
        public int cmd { get; set; }

        [DataMember]
        public int seq { get; set; }
        [DataMember]
        public int code { get; set; }
        [DataMember]
        public string status { get; set; }
        [DataMember]
        public string data { get; set; }
    }
    class map
    {
        public int type = 0;
        public map(int n)
        {
            type = n;
        }
    }
    class RateSummary : map
    {
        public RateSummary(int n) : base(n)
        {
        }
        public decimal priceSeq = 0;
        public int commodityCode = 0;
        public byte band = 0;
        public string bid = null;
        public string ask = null;
        public int bidChange = 0;
        public int bidPreviousDiff = 0;
        public string bidHigh = null;
        public string bidLow = null;
        public int swapSell = 0;
        public int swapBuy = 0;
        public int swapMultiple = 0;
        public int updateDate = 0;
        public int askChange = 0;
        public int askPreviousDiff = 0;
        public string askHigh = null;
        public string askLow = null;
        public string mid = null;
        public bool validFlag = false;
    }

    public class Quote// : PluginBase.CBase
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);


        private WebSocket4Net.WebSocket ws_tick;
        private WebSocket4Net.WebSocket ws_trade;
        //private CookieContainer cookies = new CookieContainer();
        private IHost _host;
        private Main _main;
        private int _brokerid;
        private bool stop;
        private int seq_tick;
        private int seq_trade;
        private bool trade_start;
        private Queue<string> _initName= new Queue<string>();

        private System.Threading.Timer heartbeatTimer;
        private System.Threading.Timer heartbeatTimerTR;

        private System.Threading.Timer reconnectTimer;
        private System.Threading.Timer reconnectTimerTR;

        public Dictionary<string, int> _messageToCde = new Dictionary<string, int>()
        {
            {"存在しません", OrderResult.ERROR_NOPOSISION},
            {"レートはご利用になれません", OrderResult.ERROR_SLIPPED},
            {"証拠金不足です", OrderResult.ERROR_OVERMAX}
        };

        public Quote(IHost h,  int id, Main main)
        {
            log.Debug("Start");
            _host = h;
            _brokerid = id;
            _main = main;
            stop = false;
            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, Timeout.Infinite, Timeout.Infinite);
            heartbeatTimerTR = new System.Threading.Timer(heartbeatProcTR, null, Timeout.Infinite, Timeout.Infinite);
            reconnectTimer = new System.Threading.Timer(reconnectProc, null, Timeout.Infinite, Timeout.Infinite);
            reconnectTimerTR = new System.Threading.Timer(reconnectProcTR, null, Timeout.Infinite, Timeout.Infinite);

            connect_tick();
            connect_trade();

            JObject json = new JObject();
            json.Add("accountId", _main._accountId);
            JObject retjson = sendJson("https://gx-live.fxtrade.co.jp/8088/report/queryAccount", json);
            retjson = sendJson("https://gx-live.fxtrade.co.jp/8088/report/getBalance", json);
            json.Add("page", 1);
            retjson = sendJson("https://gx-live.fxtrade.co.jp/8088/report/getOpenPositionOrders", json);
            retjson = sendJson("https://gx-live.fxtrade.co.jp/8088/report/getPendingOrders", json);
            

            log.Debug("End");
        }

        private void connect_tick()
        {
            _initName.Clear();
            seq_tick= 1;
            string url = $"wss://gx.fxtf.jp/{_main._tickPort}/ws";
            ws_tick = new WebSocket(url, /*"js.lightstreamer.com"*/"", null, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);
            ws_tick.Security.AllowUnstrustedCertificate = true;
            //ws.AutoSendPingInterval=3000;
            //ws.EnableAutoSendPing = true;
            ws_tick.Opened += new EventHandler(websocket_Opened);
            ws_tick.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            ws_tick.Closed += new EventHandler(websocket_Closed);
            ws_tick.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            ws_tick.DataReceived += new EventHandler<WebSocket4Net.DataReceivedEventArgs>(websocket_DataReceived);
            ws_tick.Open();

        }

        private void connect_trade()
        {
            seq_trade= 1;
            trade_start = false;
            string url = $"wss://gx.fxtf.jp/{_main._tradePort}/ws";
            //ws_quote = new WebSocket(url, "js.lightstreamer.com");/
            ws_trade = new WebSocket(url, /*"js.lightstreamer.com"*/"", null, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);
            ws_trade.Security.AllowUnstrustedCertificate = true;
            //ws.AutoSendPingInterval=3000;
            //ws.EnableAutoSendPing = true;
            ws_trade.Opened += new EventHandler(websocket_OpenedTR);
            ws_trade.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_ErrorTR);
            ws_trade.Closed += new EventHandler(websocket_ClosedTR);
            ws_trade.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceivedTR);
            ws_trade.DataReceived += new EventHandler<WebSocket4Net.DataReceivedEventArgs>(websocket_DataReceivedTR);
            ws_trade.Open();

        }

        public void Stop()
        {
            log.Debug("Start");
            stop = true;
            heartbeatTimer.Dispose();
            heartbeatTimerTR.Dispose();
            if (ws_tick != null)
            {
                ws_tick.Close();
            }
            ws_tick = null;
            stop = true;
            if (ws_trade != null)
            {
                ws_trade.Close();
            }
            ws_trade = null;
            log.Debug("End");
        }
        //ticket
        private void websocket_Opened(object sender, EventArgs e)
        {
            log.Debug("Start");

            _main._symbolToId.Clear();
            _main._idToSymbol.Clear();
            _main._idToPoint.Clear();
            // sendData(ws_tick, 3, seq_tick++);
            JObject json = new JObject();
            json.Add("token", _main._token_ws);
            sendData(ws_tick, 1, seq_tick++, json);

            // heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 3000);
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
            connect_tick();
        }

        private void websocket_Closed(object sender, EventArgs e)
        {
            log.Info(e.ToString());
            Console.WriteLine(e.ToString());
            ws_tick = null;
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
            //Console.WriteLine(e.Message);
            if (!stop)
            {
                receiveData(e.Message);
            }
        }

        private void websocket_DataReceived(object sender, WebSocket4Net.DataReceivedEventArgs e)
        {
            //receiveData(e.Data);


        }

        private void receiveData(string line)
        {
            JObject json = JObject.Parse(line);

            int cmd = json.SelectToken("cmd").ToObject<int>();
            int seq = 0;
            JToken jseq = json.SelectToken("seq");
            if (jseq != null)
            {
                seq = jseq.ToObject<int>();
            }
            int code = 0;
            JToken jcode=json.SelectToken("code");
            if (jcode != null)
            {
                code=jcode.ToObject<int>();
            }
            string status = "";
            JToken jstatus = json.SelectToken("status");
            if (jstatus != null)
            {
                status = jcode.ToString();
            }
            JToken data = json.SelectToken("data");

            /*if (data != null) {
                Console.WriteLine($"cmd={cmd},seq={seq},code={code},data={data.ToString()}");
            }   
            else
            {
                Console.WriteLine($"cmd={cmd},seq={seq},code={code},data=");
            } */
            switch (cmd)
            {
                case 1:
                    json = new JObject();
                    json.Add("appId", 1);
                    sendData(ws_tick, 501, seq_tick++, json);
                    heartbeatTimer.Change(60 * 1000, 60 * 1000);
                    break;
                case 99:
                    int cmd2 = data.SelectToken("cmd").ToObject<int>();
                    seq = data.SelectToken("seq").ToObject<int>();
                    if (cmd2 == 501)
                    {
                        json = new JObject();
                        json.Add("appId", 1);
                        json.Add("symbolCategoryCode", _initName.Dequeue());
                        sendData(ws_tick, 502, seq_tick++, json);
                    } else if (cmd2 == 502)
                    {
                        if (_initName.Count > 0)
                        {
                            json = new JObject();
                            json.Add("appId", 1);
                            string name = _initName.Dequeue();
                            json.Add("symbolCategoryCode", name);
                            sendData(ws_tick, 502, seq_tick++, json);
                        }
                        else
                        {
                            json = new JObject();
                            json.Add("accountId", _main._accountId);
                            json.Add("activeonly", "noexpired");
                            sendData(ws_tick, 306, seq_tick++, json);

                        }

                    }
                    else if (cmd2 == 306)
                    {
                        json = new JObject();
                        string[] sids = { "1", "2", "3", "5", "4", "7", "8", "9", "10", "11", "12", "13", "20", "15", "14", "24", "19", "23", "25", "6", "18", "21", "22", "27", "26", "17", "29", "28", "30", "16" };
                        json.Add("subscribe", new JArray(sids));
                        sendData(ws_tick, 101, seq_tick++, json);

                    }
                    break;
                case 201:
                    pushRate(data);
                    break;
                case 551:
                    _initName.Enqueue(data.SelectToken("name").ToString());
                    break;
                case 552:
                    string category = data.SelectToken("symbolCategoryCode").ToString();
                    if (category == "FX")
                    {
                        try
                        {
                            int id = data.SelectToken("num").ToObject<int>();
                            string symbol = data.SelectToken("name").ToString();
                            int point = data.SelectToken("point").ToObject<int>();
                            _main._symbolToId.Add(symbol, id);
                            _main._idToSymbol.Add(id, symbol);
                            _main._idToPoint.Add(id, point);
                        }catch (Exception ex) { 
                            log.Error(ex.Message);
                        }
                    }
                    break;
            }

        }
        private void pushRate(JToken data)
        {
            try
            {
                int id = data.SelectToken("sym").ToObject<int>();

                string symbol;
                if (_main._idToSymbol.TryGetValue(id, out symbol))
                {
                    if (_main._symbols.Contains(symbol))
                    {

                        int dislaypoint = _main._idToPoint[id];
                        decimal bid = decimal.Parse(addComma(data.SelectToken("bid").ToString(), dislaypoint));
                        decimal ask = decimal.Parse(addComma(data.SelectToken("ask").ToString(), dislaypoint));
                        Task.Run(() =>
                        {
                            _host.UpdateRates(_brokerid, symbol, bid, ask, null);
                        });
                    }

                }
            }
            catch (Exception e)
            {
                log.Error(e.Message);
            }

        }
        public string addComma(string rate, int pos)
        {
            int len = rate.Length;
            return rate.Substring(0, len + pos) + "." + rate.Substring(len + pos);
        }
        private void heartbeatProc(object obj)
        {
            if (ws_tick != null)
            {
                sendData(ws_tick, 3, seq_tick++);
            }
        }

        //Trade
        private void websocket_OpenedTR(object sender, EventArgs e)
        {
            log.Debug("Start");

            //sendData(ws_trade, 3, seq_trade++);
            JObject json = new JObject();
            json.Add("token", _main._token_ws);
            sendData(ws_trade, 1, seq_trade++, json);
        }


        private void websocket_ErrorTR(object sender, SuperSocket.ClientEngine.ErrorEventArgs e)
        {
            if (!stop)
            {
                reconnectTimerTR.Change(1000, Timeout.Infinite);
            }
        }

        private void reconnectProcTR(object obj)
        {
            connect_trade();
        }
        private void websocket_ClosedTR(object sender, EventArgs e)
        {
            log.Info(e.ToString());
            ws_trade = null;
            Console.WriteLine(e.ToString());
        }
        private void websocket_MessageReceivedTR(object sender, MessageReceivedEventArgs e)
        {
            //Console.WriteLine(e.Message);
            if (!stop)
            {
                receiveDataTR(e.Message);
            }
        }

        private void websocket_DataReceivedTR(object sender, WebSocket4Net.DataReceivedEventArgs e)
        {
            //receiveData(e.Data);


        }

        private void receiveDataTR(string line)
        {
            JObject json = JObject.Parse(line);

            int cmd = json.SelectToken("cmd").ToObject<int>();
            int seq = 0;
            JToken jseq = json.SelectToken("seq");
            if (jseq != null)
            {
                seq = jseq.ToObject<int>();
            }
            int code = 0;
            JToken jcode = json.SelectToken("code");
            if (jcode != null)
            {
                code = jcode.ToObject<int>();
            }
            string status = "";
            JToken jstatus = json.SelectToken("status");
            if (jstatus != null)
            {
                status = jstatus.ToString();
            }
            JToken data = json.SelectToken("data");

            if (data != null)
            {
                Console.WriteLine($"TR cmd={cmd},seq={seq},code={code},status={status}, data={data.ToString()}");
            }
            else
            {
                Console.WriteLine($"TR cmd={cmd},seq={seq},code={code},data=");
            }
            switch (cmd)
            {
                case 1:
                    json = new JObject();
                    sendData(ws_trade, 305, seq_trade++, json);
                      break;
                case 3:
                    break;
                case 99:
                    int cmd2 = data.SelectToken("cmd").ToObject<int>();
                    if (cmd2 == 305)
                    {
                        heartbeatTimerTR.Change(60 * 1000, 60 * 1000);

                    }
                    break;
                case 801:
                    if (code != 200)
                    {
                        string message = data.SelectToken("error").ToString();
                        _main.OnSetError("9999", message);

                    }
                    break;
                case 901:
                    _main.OnOrderResult(json);
                    break;

            }

        }
        private void heartbeatProcTR(object obj)
        {
            if (ws_trade != null)
            {
                sendData(ws_trade, 3, seq_trade++);
            }
        }
        public void SendOrder(string symbol, int lots, int side, decimal rate, string type, string orderId=null)
        {
            JObject json = new JObject();
            json.Add("account", _main._accountId.ToString());
            if (type == "C")
            {
                json.Add("clientPx", int.Parse(rate.ToString().Replace(".", "")));
                json.Add("tradeID", orderId);
            }

            json.Add("symbol", _main._symbolToId[symbol].ToString());
            json.Add("side", (side == CBase.BUY) ? "1" : "2");
            json.Add("transactTime", CBase.GetCurrentMilli());
#if DEBUG
            json.Add("orderQty", lots);
#else
            json.Add("orderQty", lots * 10);
#endif
            json.Add("ordType", "1");
            json.Add("price", int.Parse(rate.ToString().Replace(".","")));
            json.Add("openClose", type);
            json.Add("timeInForce", "3");

            sendData(ws_trade, 801, seq_trade++, json);
        }

        private void sendData(WebSocket ws, int cmd, int seq, JObject jdata=null)
        {

            JObject json = new JObject();
            json.Add("cmd", cmd);
            json.Add("seq", seq);
            if (json != null)
            {
                json.Add("data", jdata);
            }
            string param = "";
            param = JsonConvert.SerializeObject(json, Formatting.None);
            byte[] data = Encoding.UTF8.GetBytes(param);
            try
            {
                ws.Send(data, 0, data.Length);
            }catch(Exception e)
            {
                log.Error(e.Message);
            }
        }

        private ErrorInfo ConvertToErrorInfo(string message)
        {
            log.Info("ConvertToError:" + message);
            ErrorInfo info = new ErrorInfo();
#pragma warning disable CS0219 // 変数 'code' は割り当てられていますが、その値は使用されていません
            int code = OrderResult.ERROR_OTHER;
#pragma warning restore CS0219 // 変数 'code' は割り当てられていますが、その値は使用されていません
            info.Code= ConvertToErrorToCode(message);
            info.Message = message;
            return info;
        }
        private int ConvertToErrorToCode(string message)
        {
            int code = 0;
            _messageToCde.TryGetValue(message, out code);
            return code;
        }

        private JObject sendJson(string url, JObject json)
        {
            JObject retjson = null;
            try
            {

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                req.Method = "POST";

                string param = "";
                param = JsonConvert.SerializeObject(json, Formatting.None);
                byte[] data = Encoding.UTF8.GetBytes(param);

                req.ContentType = "application/json";
                req.UserAgent = Main._agent;
                req.KeepAlive = true;
                req.Host = "gx.fxtf.jp";
                WebHeaderCollection col = req.Headers;
                col.Add("login-token", _main._token);
                col.Add("accept-encoding", "gzip");
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                string text;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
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
                        retjson = JObject.Parse(text);
                    }
                }

            }
            catch (Exception e)
            {
                log.Error("HeartBeat off error1:" + e.Message);

            }
            return retjson;
        }
 

    }
}
