using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace PluginGMO
{
    //通常注文レスポンス
    [DataContract]
    public class OrderResultConstruct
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
            public string yakujoRate { get; set; }
            [DataMember]
            public string yakujoSuryo { get; set; }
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
            public string yakujoRate { get; set; }
            [DataMember]
            public string yakujoSuryo { get; set; }
        }

        [DataMember]
        public List<TgSummary> tategyokuSummary { get; set; }
        [DataContract]
        public class TgSummary
        {
            [DataMember]
            public string baibai { get; set; }
            [DataMember]
            public string tategyokuSuryo { get; set; }
            [DataMember]
            public string tategyokuRate { get; set; }
        }

        [DataMember]
        public List<TgDetail> tategyokuDEtail { get; set; }
        [DataContract]
        public class TgDetail
        {
            [DataMember]
            public string baibai { get; set; }
            [DataMember]
            public string tategyokuSuryo { get; set; }
            [DataMember]
            public string tategyokuRate { get; set; }
        }

        [DataMember]
        public string kessaiSoneki { get; set; }

    }



  
}
