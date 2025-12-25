using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using WebSocket4Net;

namespace PluginGMO
{
    class map
    {
        public int type = 0;
        public map(int n)
        {
            type = n;
        }
    }
    public class predata
    {
        public decimal bid;
        public decimal ask;
        public string extra;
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
        private const int MessageHeader = 50;
        private const int RateSummary = 12;
        private const int RateSummarySnapshotResponse = 64;
        private const int RateSummarySubscribeResponse = 62;
        private const int Signal = 20;
        private const int SignalSnapshotResponse = 114;
        private const int SignalSubscribeResponse = 112;
        private const int KeepAlive = 51;
        //public static HashSet<int> _symbolids = new HashSet<int>();
        public Dictionary<int, string> _idToSymbol2 = new Dictionary<int, string>();

        private enum ThriftType
        {
            STOP = 0,
            VOID = 1,
            BOOL = 2,
            BYTE = 3,
            DOUBLE = 4,
            I16 = 6,
            I32 = 8,
            I64 = 10,
            STRING = 11,
            STRUCT = 12,
            MAP = 13,
            SET = 14,
            LIST = 15

        }

        private WebSocket4Net.WebSocket ws;
        //private CookieContainer cookies = new CookieContainer();
        private int[] encode_type = new int[16];
        private int[] decode_type = new int[16];
        private string[] escape_table = new string[256];
        private long correlation_id = CBase.GetCurrentMilli() * 10;
        private IHost _host;
        private string jsessionid = null;
        private Main _main;
        private int _brokerid;
        private bool stop;
        private System.Threading.Timer reconnectTimer;

#if PREDATA
        private const int premax = 3;
        public Dictionary<string, Queue<predata>> pre = new Dictionary<string, Queue<predata>>();
#endif
#if PREDATA1
        public Dictionary<string, predata> pre = new Dictionary<string, predata>();
#endif
        public Quote(IHost h, string jsid, int id, Main main)
        {
            log.Debug("Start");
            _host = h;
            _brokerid = id;
            jsessionid = jsid;
            _main = main;
            encode_type[0/* STOP */] = 0/* STOP */;
            encode_type[2/* BOOL */] = 1/* BOOLEAN_TRUE */;
            encode_type[3/* BYTE */] = 3/* BYTE */;
            encode_type[6/* I16 */] = 4/* I16 */;
            encode_type[8/* I32 */] = 5/* I32 */;
            encode_type[10/* I64 */] = 6/* I64 */;
            encode_type[4/* DOUBLE */] = 7/* DOUBLE */;
            encode_type[11/* STRING */] = 8/* BINARY */;
            encode_type[15/* LIST */] = 9/* LIST */;
            encode_type[14/* SET */] = 10/* SET */;
            encode_type[13/* MAP */] = 11/* MAP */;
            encode_type[12/* STRUCT */] = 12/* STRUCT */;
            decode_type[0/* STOP */] = 0/* STOP */;
            decode_type[2/* BOOLEAN_FALSE */] = 2/* BOOL */;
            decode_type[1/* BOOLEAN_TRUE */] = 2/* BOOL */;
            decode_type[3/* BYTE */] = 3/* BYTE */;
            decode_type[4/* I16 */] = 6/* I16 */;
            decode_type[5/* I32 */] = 8/* I32 */;
            decode_type[6/* I64 */] = 10/* I64 */;
            decode_type[7/* DOUBLE */] = 4/* DOUBLE */;
            decode_type[8/* BINARY */] = 11/* STRING */;
            decode_type[9/* LIST */] = 15/* LIST */;
            decode_type[10/* SET */] = 14/* SET */;
            decode_type[11/* MAP */] = 13/* MAP */;
            decode_type[12/* STRUCT */] = 12/* STRUCT */;

            for (int i = 0; i < 256; i++)
            {
                if (i > 32 && i < 127)
                    escape_table[i] = Convert.ToChar(i).ToString();
                else
                {
                    escape_table[i] = '%' + i.ToString("X2");
                }
            }
            reconnectTimer = new System.Threading.Timer(reconnectProc, null, Timeout.Infinite, Timeout.Infinite);
            connect();
        }
        private void connect()
        {
            stop = false;
            ws = new WebSocket("wss://fxr.click-sec.com/websocket?deflate=1&pong=1","", null, sslProtocols: SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls);
            //ws.AllowUnstrustedCertificate = true;
            ws.Security.AllowUnstrustedCertificate = true;
            ws.EnableAutoSendPing = false;
            //ws.AutoSendPingInterval = 30000;
            ws.Opened += new EventHandler(websocket_Opened);
            ws.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            ws.Closed += new EventHandler(websocket_Closed);
            ws.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            ws.DataReceived += new EventHandler<DataReceivedEventArgs>(websocket_DataReceived);
            ws.Open();
            log.Debug("End");
        }

        public void Stop()
        {
            log.Debug("Start");
            stop = true;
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
            sendSubscribeSignal();
            sendSubscribePrice();
            log.Debug("End");
        }
        private void sendSubscribePrice()
        {
            //byte[] buf = new byte[100];
            MemoryStream ms = new MemoryStream();

            ms.WriteByte(1);
            ms.WriteByte(0);
            ms.WriteByte(2);
            ms.WriteByte(50);
            ms.WriteByte(0);  //correlation_id/Date size
            ms.WriteByte(17); //

            ms.WriteByte(22);     //type I64
            writeI64(ms, correlation_id++);
            ms.WriteByte(22);     //type I64
            writeI64(ms, CBase.GetCurrentMilli());

            ms.WriteByte(17);
            ms.WriteByte(0);
            ms.WriteByte(61);
            ms.WriteByte(0);
            ms.WriteByte(5);
            ms.WriteByte(20);
            ms.WriteByte(2);
            ms.WriteByte(19);
            ms.WriteByte(1);
            ms.WriteByte(0);

            ws.Send(ms.ToArray(), 0, (int)ms.Length);

        }
        private void sendSubscribeSignal()
        {
            if (jsessionid != null)
            {
                MemoryStream ms = new MemoryStream();

                ms.WriteByte(1);
                ms.WriteByte(0);
                ms.WriteByte(2);
                ms.WriteByte(50);
                ms.WriteByte(0);  //correlation_id/Date size
                ms.WriteByte(17); //

                ms.WriteByte(22);     //type I64
                writeI64(ms, correlation_id++);
                ms.WriteByte(22);     //type I64
                writeI64(ms, CBase.GetCurrentMilli());

                ms.WriteByte(17);
                ms.WriteByte(0);
                ms.WriteByte(111);
                byte[] sid = System.Text.Encoding.UTF8.GetBytes(jsessionid);
                ms.WriteByte(0);
                ms.WriteByte((byte)(sid.Length & 0xFF));
                ms.WriteByte(24);
                ms.WriteByte((byte)(sid.Length & 0xFF));
                ms.Write(sid, 0, sid.Length);
                ms.WriteByte(4);
                ms.WriteByte(144);
                ms.WriteByte(1);
                ms.WriteByte(2);
                ms.WriteByte(0);

                ws.Send(ms.ToArray(), 0, (int)ms.Length);
            }
        }

        private void websocket_Error(object sender, SuperSocket.ClientEngine.ErrorEventArgs e)
        {
        } 
        private void websocket_Closed(object sender, EventArgs e)
        {
            if (!stop)
            {
                reconnectTimer.Change(1000, Timeout.Infinite);
                log.Info("recconect tquote");
                Console.WriteLine("recconect tquote");
            } 
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
        }

        private void websocket_DataReceived(object sender, DataReceivedEventArgs e)
        {
            receiveData(e.Data);


        }
        private void reconnectProc(object obj)
        {
            connect();
        }

        private void receiveData(byte[] data)
        {
            List<map> n = decodeThrift(data);
            List<object> r = new List<object>();
            foreach (map c in n)
            {
                switch (c.type)
                {
                    case MessageHeader:
                        //t = c;
                        //Console.WriteLine("MessageHeader");
                        break;
                    case RateSummary:
                        RateSummary s = (RateSummary)c;
                        Task.Run(() =>
                        {
                            string symbol = null;
                            if (_idToSymbol2.TryGetValue(s.commodityCode, out symbol))
                            {
                                decimal bid = Decimal.Parse(s.bid);
                                decimal ask = Decimal.Parse(s.ask);
                                string extra = s.priceSeq.ToString();
                                if (!string.IsNullOrEmpty(extra))
                                {
                                    Task.Run(() =>
                                    {

                                        _host.UpdateRates(_brokerid, symbol, bid, ask, extra);
                                    });
                                    if (!_main.latest_busy)
                                    {
                                        _main.latest_symbol = symbol;
                                        _main.latest_rate = bid;
                                    }
                                }
#if PREDATA
                                try
                                {

                                    Queue<predata> p;
                                    if (!pre.TryGetValue(symbol, out p))
                                    {

                                        p = new Queue<predata>();
                                        pre.Add(symbol, p);
                                    }
                                    predata pd = new predata();
                                    pd.bid = bid;
                                    pd.ask = ask;
                                    pd.extra = extra;
                                    p.Enqueue(pd);
                                    while (p.Count() > premax)
                                        p.Dequeue();
                                }
                                catch { }
#endif
#if PREDATA1
                                try
                                {

                                    predata p;
                                    if (!pre.TryGetValue(symbol, out p))
                                    {

                                        p = new predata();
                                        pre.Add(symbol, p);
                                    }
                                    p.bid = bid;
                                    p.ask = ask;
                                    p.extra = extra;
                                }
                                catch { }
#endif
                            }
                        });
                        break;
                    case RateSummarySnapshotResponse:
                        // o || i.stop_polling();
                        Console.WriteLine("RateSummarySnapshotResponse");
                        break;
                    case RateSummarySubscribeResponse:
                        //i.start_polling();
                        Console.WriteLine("RateSummarySubscribeResponse");
                        break;
                    case Signal:
                        //a.signalTimestamp = c.timestamp,
                        //a.signalHandler && a.signalHandler();
                        Console.WriteLine("Signal");
                        break;
                    case SignalSnapshotResponse:
                        //a.stopSignalPolling();
                        Console.WriteLine("SignalSnapshotResponse");
                        break;
                    case SignalSubscribeResponse:
                        //a.startSignalPolling();
                        Console.WriteLine("SignalSubscribeResponse");
                        break;
                    case KeepAlive:
                        Console.WriteLine("KeepAlive");
                        break;
                }
            }
            /*if (r.Count > 0)
            {
                foreach (RateSummary s in r)
                {
                    string d = String.Format("{0}:Bid={1}, Ask={2}", j[s.commodityCode], s.bid, s.ask);
                 }
            } */
        }

        private List<map> decodeThrift(byte[] s)
        {
            int p = 127 & s[0];
            if (1 != p)
            {
                throw new Exception("invalid protocol version");
            }
            int t = 1;
            if ((128 & s[0]) != 0)
            {
                byte[] r = new byte[s.Length + 4];
                Buffer.BlockCopy(s, 1, r, 0, s.Length - 1);
                r[s.Length - 1] = 0;
                r[s.Length] = 0;
                r[1 + s.Length] = 255;
                r[2 + s.Length] = 255;
                try
                {
                    using (MemoryStream comps = new MemoryStream(r))
                    using (DeflateStream zlibs = new DeflateStream(comps, CompressionMode.Decompress))
                    using (MemoryStream ress = new MemoryStream())
                    {
                        zlibs.CopyTo(ress);
                        s = ress.ToArray();
                    }
                }
                catch (Exception exception)
                {
                    Console.WriteLine(exception.ToString());
                    // do something !
                }
                t = 0;
            }

            int c = s[t + 1] + 256 * s[t];
            List<map> S = new List<map>();
            t += 2;
            for (int a = 0; c > a; a++)
            {
                byte n = s[t];
                t++;
                int y = s[t + 1] + 256 * s[t];
                t += 2;
                switch (n)
                {
                    case MessageHeader:
                        S.Add(new map(n));
                        break;
                    case RateSummary:
                        byte[] r = new byte[2048];
                        Buffer.BlockCopy(s, t, r, 0, y);
                        RateSummary rt = RateSummaryRead(r);
                        S.Add(rt);
                        break;
                    case RateSummarySnapshotResponse:
                        S.Add(new map(n));
                        break;
                    case RateSummarySubscribeResponse:
                        S.Add(new map(n));
                        break;
                    case Signal:
                        S.Add(new map(n));
                        break;
                    case SignalSnapshotResponse:
                        S.Add(new map(n));
                        break;
                    case SignalSubscribeResponse:
                        S.Add(new map(n));
                        break;
                    case KeepAlive:
                        S.Add(new map(n));
                        break;
                }
                //var o = new class_map[n];
                //o.read(_);
                t += y;
                //S.push(o);
            }

            return S;
        }

        private int boolean_value_cache = 0;
        private RateSummary RateSummaryRead(byte[] r)
        {
            int last_field_id = 0;
            //this.last_field = [];
            //this.boolean_value_cache = null;
            MemoryStream ms = new MemoryStream(r);
            RateSummary rt = new RateSummary(RateSummary);
            while (true)
            //for (true.readStructBegin(); ;)
            {
                int type = ms.ReadByte();
                if (type == 0/* STOP */)
                {
                    break;
                }
                if (type == 1/* BOOLEAN_TRUE */)
                    boolean_value_cache = 1;
                else if (type == 2/* BOOLEAN_FALSE */)
                    boolean_value_cache = -1;
                int id;
                int modifier = (type & 0xf0) >> 4;
                type = type & 0x0f;
                if (modifier == 0)
                {
                    // not a delta. look ahead for the zigzag varint field id.
                    id = this.readI16(ms);
                }
                else
                {
                    // has a delta. add the delta to the last read field id.
                    id = last_field_id + modifier;
                }
                // var i = e[0];//.readFieldBegin();
                int t = decode_type[type];
                //int r = id;
                //if (t == Thrift.Type.STOP)
                //    break;
                last_field_id = id;
                switch (id)
                {
                    case 1:
                        if (t == (int)ThriftType.I64)
                        {
                            rt.priceSeq = readI64(ms);
                        }
                        else
                        {
                            skip(ms, t);
                        }
                        break;
                    case 2:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.commodityCode = readI16(ms);
                        }
                        else
                        {
                            skip(ms, t);
                        }
                        break;
                    case 3:
                        if (t == (int)ThriftType.BYTE)
                        {
                            rt.band = readByte(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 4:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.bid = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 5:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.ask = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 6:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.bidChange = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 7:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.bidPreviousDiff = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 8:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.bidHigh = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 9:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.bidLow = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 10:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.swapSell = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 11:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.swapBuy = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 12:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.swapMultiple = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 13:
                        if (t == (int)ThriftType.I32)
                        {
                            rt.updateDate = readI32(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 14:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.askChange = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 15:
                        if (t == (int)ThriftType.I16)
                        {
                            rt.askPreviousDiff = readI16(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 16:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.askHigh = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 17:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.askLow = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 18:
                        if (t == (int)ThriftType.STRING)
                        {
                            rt.mid = readString(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    case 19:
                        if (t == (int)ThriftType.BOOL)
                        {
                            rt.validFlag = readBool(ms);
                        }
                        else { skip(ms, t); }
                        break;
                    default:
                        skip(ms, t);
                        break;
                }
            }
            return rt;

        }
        private void skip(MemoryStream m, int type)
        {
            switch (type)
            {
                case 2/* BOOL */:
                    readBool(m);
                    break;
                case 3/* BYTE */:
                    readByte(m);
                    break;
                case 6/* I16 */:
                    readI16(m);
                    break;
                case 8/* I32 */:
                    readI32(m);
                    break;
                case 10/* I64 */:
                    readI64(m);
                    break;
                case 4/* DOUBLE */:
                    //readDouble();
                    break;
                case 11/* STRING */:
                    readString(m);
                    break;
                case 12/* STRUCT */:
                    /*readStructBegin();
                    for (;;)
                    {
                        var scheme = this.readFieldBegin();
                        if (scheme.ftype === 0)// STOP 
                            break;
                        this.skip(scheme.ftype);
                        this.readFieldEnd();
                    }
                    this.readStructEnd();   */
                    break;
                case 13/* MAP */:
                    /*var map = this.readMapBegin();
                    for (i = 0; i < map.size; i++)
                    {
                        this.skip(map.ktype);
                        this.skip(map.vtype);
                    }
                    this.readMapEnd();*/
                    break;
                case 14/* SET */:
                    /*var set = this.readSetBegin();
                    for (i = 0; i < set.size; i++)
                    {
                        this.skip(set.etype);
                    }
                    this.readSetEnd();*/
                    break;
                case 15/* LIST */:
                    /*var list = this.readListBegin();
                    for (i = 0; i < list.size; i++)
                    {
                        this.skip(list.etype);
                    }
                    this.readListEnd();*/
                    break;
                default:
                    //throw "invalid type";
                    break;
            }
        }

        private bool readBool(MemoryStream m)
        {
            if (boolean_value_cache != 0)
            {
                bool b = (boolean_value_cache == 1);
                boolean_value_cache = 0;
                return b;
            }
            return (m.ReadByte() == 1)/* BOOLEAN_TRUE */;
        }
        private byte readByte(MemoryStream m)
        {
            return (byte)m.ReadByte();
        }
        private int readI16(MemoryStream m)
        {
            return zigzagToInt(readVarint32(m));
        }
        private int readI32(MemoryStream m)
        {
            return zigzagToInt(readVarint32(m));
        }
        private decimal readI64(MemoryStream m)
        {
            return zigzagToLong(readVarint64(m));
        }
        private string readString(MemoryStream m)
        {
            int length = readVarint32(m);
            if (length < 0 || length > 512)
            {
                throw new Exception("error");
            }
            //console.log ('length: %d', length );
            if (length == 0)
                return "";
            string buffer = "";
            for (var i = 0; i < length; i++)
            {
                byte c = (byte)m.ReadByte();
                //console.log( 'char code: %d, %s, %s', c, c.toString (16), escape_table[c] );
                buffer += escape_table[c];
            }
            //console.log ('s = [%s]', buffer.join ('') );
            return HttpUtility.UrlDecode(buffer);
        }

        private int readVarint32(MemoryStream m)
        {
            int n = 0;
            int shift = 0;
            while (true)
            {
                byte b = (byte)m.ReadByte();
                n = n | ((b & 0x7f) << shift);
                if ((b & 0x80) != 0x80)
                    break;
                shift += 7;
            }
            return n;
        }

        private decimal readVarint64(MemoryStream m)
        {
            decimal n = Decimal.Zero;
            decimal shift = Decimal.One;
            while (true)
            {
                byte b = (byte)m.ReadByte();
                n = n + (new Decimal(b & 0x7f) * shift);
                if ((b & 0x80) != 0x80)
                    break;
                shift *= 128;
            }
            return n;
        }

        private void writeVarint64(MemoryStream m, long n)
        {

            for (var i = 0; i < 10; i++)
            {
                if (n < 128)
                {
                    m.WriteByte((byte)n);
                    break;
                }
                else
                {
                    m.WriteByte((byte)((n % 0x80) | 0x80));
                    n /= 128;
                }
            }
        }

        private void writeI64(MemoryStream m, long n)
        {
            writeVarint64(m, longToZigzag(n));
        }

        private long longToZigzag(long n)
        {
            if (n < 0)
            {
                n = -n;
                n *= 2;
                n--;
                return n;
            }
            else
            {
                n *= 2;
                return n;
            }
        }


        private decimal zigzagToLong(decimal n)
        {
            if (n % 2 > 0)
            {
                n++;
                n /= 2;
                return -n;
            }
            else
            {
                return n / 2;
            }
        }
        private int zigzagToInt(int n)
        {
            return (n >> 1) ^ -(n & 1);
        }

    }
}
