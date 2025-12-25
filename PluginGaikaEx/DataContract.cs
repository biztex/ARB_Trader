using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace PluginGaikaEx
{
    //プレ注文レスポンス
    [DataContract]
    public class OrderPreContract
    {

        [DataMember]
        public Header common { get; set; }

        [DataContract]
        public class Header
        {
            [DataMember]
            public int STATUS { get; set; }
            [DataMember]
            public string SERVERTIME { get; set; }
            [DataMember]
            public string ERRMSG { get; set; }
            [DataMember]
            public int CONTINUE { get; set; }
        }
        [DataMember]
        public Data data { get; set; }

        [DataContract]
        public class Data
        {
            [DataMember]
            public string RKEY { get; set; }
        }
    }
    //通常注文レスポンス
    [DataContract]
    public class OrderResultContract
    {

        [DataMember]
        public Header common { get; set; }

        [DataContract]
        public class Header
        {
            [DataMember]
            public int STATUS { get; set; }
            [DataMember]
            public string SERVERTIME { get; set; }
            [DataMember]
            public string ERRMSG { get; set; }
            [DataMember]
            public int CONTINUE { get; set; }
        }
        [DataMember]
        public Result result { get; set; }
        [DataContract]
        public class Result
        {
            [DataMember]
            public int RESULT { get; set; }
        }
        [DataMember]
        public Data data { get; set; }

        [DataContract]
        public class Data
        {
            [DataMember(Name = "2")]
            public D2 two;
            [DataContract]
            public class D2
            {
                [DataMember(Name = "0")]
                public D0 zero;
                [DataContract]
                public class D0
                {
                    [DataMember]
                    public int COMCD { get; set; }
                    [DataMember]
                    public int BUYSELL { get; set; }
                    [DataMember]
                    public int TOTAL { get; set; }
                    [DataMember]
                    public decimal AVERAGE { get; set; }
                    [DataMember]
                    public int COUNT { get; set; }
                    [DataMember]
                    public List<PositionData> positiondata { get; set; }
                    [DataMember]
                    public MaxMount maxmount { get; set; }
                    [DataContract]
                    public class MaxMount
                    {
                        [DataMember]
                        public List<int> mount { get; set; }
                    }


                }
            }
        }

        [DataMember]
        public DoneInfos doneInfo { get; set; }
        [DataContract]
        public class DoneInfos{
            [DataMember]
            public List<DoneInfo> DONEINFO { get; set; }
        }
        [DataContract]
        public class DoneInfo
        {
            [DataMember]
            public string ORDERNO { get; set; }
            [DataMember]
            public int COMCD { get; set; }
            [DataMember]
            public int SETTLEAMOUNT { get; set; }
            [DataMember]
            public int BUYSELL { get; set; }
            [DataMember]
            public decimal DONEPRICE { get; set; }
            [DataMember]
            public int EODIV { get; set; }

        }
        [DataContract]
        public class PositionData
        {
            [DataMember]
            public int UNSETTLED { get; set; }
            [DataMember]
            public decimal PRICE { get; set; }
        }

    }

    //指値逆指値同時注文レスポンス
    [DataContract]
    public class OrderWithStopLossResultContract
    {
        [DataMember]
        public int responseStatus { get; set; }
        [DataMember]
        public string responseDatetime { get; set; }
        [DataMember]
        public List<Error> errorMessage { get; set; }

        [DataContract]
        public class Error
        {
            [DataMember]
            public string errorMessageText { get; set; }
        }

        [DataMember]
        public List<NkcResponse> nariyukiKessaiChumonResponse { get; set; }
        [DataContract]
        public class NkcResponse
        {
            [DataMember]
            public string chumonBango { get; set; }
            [DataMember]
            public string tategyokuBango { get; set; }
            [DataMember]
            public decimal yakujoRate { get; set; }
            [DataMember]
            public int yakujoSuryo { get; set; }
        }

        [DataMember]
        public NcResponse nariyukiChumonResponse { get; set; }
        [DataContract]
        public class NcResponse
        {
            [DataMember]
            public string chumonBango { get; set; }
            [DataMember]
            public string tategyokuBango { get; set; }
            [DataMember]
            public decimal yakujoRate { get; set; }
            [DataMember]
            public int yakujoSuryo { get; set; }
        }

        [DataMember]
        public ScResponse sashineChumonResponse { get; set; }
        [DataContract]
        public class ScResponse
        {
            [DataMember]
            public string chumonBango { get; set; }
        }

        [DataMember]
        public GcResponse gyakusashineChumonResponse { get; set; }
        [DataContract]
        public class GcResponse
        {
            [DataMember]
            public string chumonBango { get; set; }
        }

        [DataMember]
        public List<TgSummary> tategyokuSummary { get; set; }
        [DataContract]
        public class TgSummary
        {
            [DataMember]
            public int baibai { get; set; }
            [DataMember]
            public int tategyokuSuryo { get; set; }
            [DataMember]
            public decimal tategyokuRate { get; set; }
        }

        [DataMember]
        public List<TgDetail> tategyokuDEtail { get; set; }
        [DataContract]
        public class TgDetail
        {
            [DataMember]
            public int baibai { get; set; }
            [DataMember]
            public int tategyokuSuryo { get; set; }
            [DataMember]
            public decimal tategyokuRate { get; set; }
        }

    }

  
}
