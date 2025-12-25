using MessagePack;
using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using WebSocket4Net;

namespace PluginCentral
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

    public class Quote// : PluginBase.CBase
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);
        public static Dictionary<int, string> _idToSymbol2 = new Dictionary<int, string>();

        private WebSocket4Net.WebSocket ws;
        //private CookieContainer cookies = new CookieContainer();
        private IHost _host;
        private Main _main;
        private int _brokerid;
        private bool stop;

        private System.Threading.Timer heartbeatTimer;
        private System.Threading.Timer reconnectTimer;

        public Quote(IHost h,  int id, Main main)
        {
            log.Debug("Start");
            _host = h;
            _brokerid = id;
            _main = main;
            stop = false;
            reconnectTimer = new System.Threading.Timer(reconnectProc, null, Timeout.Infinite, Timeout.Infinite);

            connect();
            log.Debug("End");
        }

        private void connect()
        {
            ws = new WebSocket("wss://spd.ctfx.jp/SMOPriceDistributor/SMOPriceDistributor", "1", null, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);
            //ws = new WebSocket("wss://spd.ctfx.jp/SMOPriceDistributor/SMOPriceDistributor", "1");
            ws.Security.AllowUnstrustedCertificate = true;
            //ws.AutoSendPingInterval=20000;
            
            //ws.EnableAutoSendPing = true;
            ws.Opened += new EventHandler(websocket_Opened);
            ws.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            ws.Closed += new EventHandler(websocket_Closed);
            ws.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            ws.DataReceived += new EventHandler<DataReceivedEventArgs>(websocket_DataReceived);
            ws.Open();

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
        private void websocket_Opened(object sender, EventArgs e)
        {
            log.Debug("Start");

            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 3000);
        }
        private void heartbeatProc(object obj)
        {
            try
            {
                ws.Send("hertbeat");
            }catch(Exception e)
            {
                log.Error(e.Message);
            }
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
            connect();
        }

        private void websocket_Closed(object sender, EventArgs e)
        {
            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
            }
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
        }

        private void websocket_DataReceived(object sender, DataReceivedEventArgs e)
        {
            receiveData(e.Data);


        }

        private void receiveData(byte[] data)
        {
            dynamic dd = MessagePackSerializer.Deserialize<dynamic>(data);
            if (dd[0] == 0)
            {
                for (int i = 1; i < ((object[])dd).Length - 1; i++)
                {
                    int ix = i;
                    Task.Run(() =>
                    {
                        try
                        {
                            string symbol = null;
                            if (_idToSymbol2.TryGetValue(dd[ix][0], out symbol))
                            {
                                decimal bid = decimal.Parse(dd[ix][2]);
                                decimal ask = decimal.Parse(dd[ix][3]);
                                _host.UpdateRates(_brokerid, symbol, bid, ask, null);
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("rate convert error:" + e.Message);
                        }
                    });
                }
            }

        }

 
    }
}
