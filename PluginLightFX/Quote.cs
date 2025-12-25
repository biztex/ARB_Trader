using Newtonsoft.Json.Linq;
using PluginBase;
using SuperSocket.ClientEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using WebSocket4Net;

namespace PluginLightFX
{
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

    public class Quote
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        private WebSocket4Net.WebSocket ws;
        private CookieContainer _cookies;
        private int _brokerid;
        private string _token;
        private string _tokenname;
        private IHost _host;
        private System.Threading.Timer heartbeatTimer=null;
        private Main _main;
        private int  _id;
        private System.Threading.Timer reconnectTimer;

        private bool stop;
        private int retrycount;
        public Quote(CookieContainer cookies, string token, string tokenname, IHost host, int id, Main m)
        {
            log.Debug("Start");
            _cookies = cookies;
            _brokerid = id;
            _token = token;
            _tokenname = tokenname;
            _host = host;
            _main = m;
 
            reconnectTimer = new System.Threading.Timer(reconnectProc, null, Timeout.Infinite, Timeout.Infinite);
            retrycount = 0;
            connect();
        }
        private void connect()
        {
            stop = false;

            List<KeyValuePair<string, string>> cookie = new List<KeyValuePair<string, string>>();
            CookieCollection cc = _cookies.GetCookies(new Uri("https://fxtrader.lightfx.jp/express"));
            foreach (System.Net.Cookie ck in cc)
            {
                KeyValuePair<string, string> kp = new KeyValuePair<string, string>(ck.Name, ck.Value);
                cookie.Add(new KeyValuePair<string, string>(ck.Name, ck.Value));
            }
            string url = string.Format("wss://fxtrader.lightfx.jp/express/rest/realtime?{0}={1}&s={2}&t=3_{2}", _tokenname, _token, CBase.GetCurrentMilli());

            ws = new WebSocket(url, "", cookie, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);

            // ws.AllowUnstrustedCertificate = true;
            SecurityOption sop = ws.Security;
            sop.AllowUnstrustedCertificate = true;
            sop.AllowCertificateChainErrors = true;
            //sop.AllowUnstrustedCertificate = true;

            ws.Opened += new EventHandler(websocket_Opened);
            ws.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            ws.Closed += new EventHandler(websocket_Closed);
            ws.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            ws.DataReceived += new EventHandler<DataReceivedEventArgs>(websocket_DataReceived);
            //ws.EnableAutoSendPing = true;
            //ws.AutoSendPingInterval = 10;
            ws.Open();

            log.Debug("End");
        }

        public void Stop()
        {
            log.Debug("Start");
            stop = true;
            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
                heartbeatTimer = null;
            }
            if (ws != null)
            {
                ws.Close();
            }
            ws = null;
            log.Debug("End");
        }
        private void reconnectProc(object obj)
        {
            connect();
        }
        private void websocket_Opened(object sender, EventArgs e)
        {
            log.Debug("Start");
            sendSubscribeSignal();
            log.Debug("End");
        }
        private void sendSubscribeSignal()
        {
            string[] data = { "POSITION", "QUOTE", "COMMON", "CUSTOMER","STATEMENT" };

            //string ms;
            _id = 1;
            foreach (string s in data)
            {
                JObject json = new JObject();
                json.Add("id", _id.ToString());
                json.Add("action", "SUBSCRIBE");
                json.Add("event", s);
                json.Add("snapshot",(_id<3)?"REPLY":"NOP");
                send(json.ToString());
                _id++;
            }
            _id++;
            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 10000, 10000);
            Thread.Sleep(500);
            JObject json2 = new JObject();
            json2.Add("id", _id.ToString());
            json2.Add("action", "SUBSCRIBE");
            json2.Add("event", "CHART");
            json2.Add("snapshot", "NOP");
            send(json2.ToString());
            _id++;
        }
        private void send(string ms)
        {
            while (ws.State != WebSocketState.Open) { }
            ws.Send(ms);
        }

        private void websocket_Error(object sender, SuperSocket.ClientEngine.ErrorEventArgs e)
        {
            log.Error("quote error:" + e.Exception.Message);
        }
        private void websocket_Closed(object sender, EventArgs e)
        {
            if (!stop)
            {
                if (retrycount++ < 3)
                {
                    reconnectTimer.Change(1000, Timeout.Infinite);
                    log.Info("recconect tquote");
                    Console.WriteLine("recconect tquote");
                }
                else
                {
                    //_host.SetErrorAndRestart($"[{_main.Prefix}]レートの配信が停止しましたので再接続します", 30);
                    _main.Status = CBase.STATUS_DISCONNECTED;
                }
            }
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
            //Console.WriteLine(e.Message);
            receiveData(e.Message);
        }

        private void websocket_DataReceived(object sender, DataReceivedEventArgs e)
        {


        }

        private void receiveData(string data)
        {
            JObject body = JObject.Parse(data);
            JToken type = body.SelectToken("event");//.ToString();
            if (type != null)
            {
                switch (type.ToString())
                {
                    case "QUOTE":
                        {
                            try
                            {
                                JArray prices = (JArray)body.SelectToken("data");
                                if (prices != null)
                                {
                                    foreach (JToken price in prices)
                                    {
                                        string extraid = (string)price[0];
                                        int symbolid = (int)price[2];
                                        if (symbolid <= _main._idToSymbol.Count)
                                        {
                                            decimal ask = (decimal)price[7];
                                            decimal bid = (decimal)price[8];
                                            Task.Run(() =>
                                            {
                                                _host.UpdateRates(_brokerid, _main._idToSymbol[symbolid], bid, ask, extraid);
                                            });
                                        }
                                    }
                                }
                            }
                            catch (Exception e)
                            {
                                log.Error("receiveData price error:" + e.Message);
                            }
                            break;
                        }
                    /*case "RESULT":
                        {
                            try
                            {
                                JToken res = body.SelectToken("data");
                                _main._tokenToResult.Add(res.SelectToken("token").ToString(), res);
                            }
                            catch ( Exception e)
                            {
                                log.Error("result error:"+e.Message);
                            }
                            break;
                        }*/
                    case "POSITION":
                        {
                            log.Info("Position:" + body.ToString());
                            try
                            {
                                JArray positions = (JArray)body.SelectToken("data").SelectToken("data").SelectToken("contracts");
                                if (positions.Count > 0)
                                {
                                    foreach (JToken pos in positions)
                                    {
                                        PositionInfo info = null;
                                        int symbolid = (int)pos.SelectToken("symbolId");
                                        if (!_main._symbolIdToPosition.TryGetValue(symbolid, out info))
                                        {
                                            info = new PositionInfo();
                                            _main._symbolIdToPosition.Add(symbolid, info);
                                        }
                                        info.set(pos.SelectToken("id").ToString(),
                                                 (int)pos.SelectToken("side"),
                                                 (int)pos.SelectToken("openVolume"),
                                                 (decimal)pos.SelectToken("openPrice"),
                                                 (long)pos.SelectToken("openTime"),
                                                 true);


                                    }
                                }
                               /* else
                                {
                                    PositionInfo info = null;
                                    if (!_main._symbolIdToPosition.TryGetValue(_main._symbolid, out info))
                                    {
                                        info = new PositionInfo();
                                        _main._symbolIdToPosition.Add(_main._symbolid, info);
                                    }
                                    info.Id = "none";
                                } */


                            }
                            catch (Exception e)
                            {
                                log.Error("result error:" + e.Message);
                            }
                            break;
                        }
                    case "COMMON":
                        break;
                    case "CUSTOMER":
                        break;
                    case "STATEMENT":
                        break;
                    case "CHART":
                        break;
                    default:
                        break;

                }
            }
            else
            {
                //Console.WriteLine(data);
            }
        }
        private void heartbeatProc(object obj)
        {
            try
            {
                JObject json = new JObject();
                json.Add("id", _id.ToString());
                json.Add("action", "PING");
                send(json.ToString());
                _id++;

            }
            catch (Exception e)
            {
                log.Error("heartbeat error:" + e.Message);

            }

        }


    }
}

 