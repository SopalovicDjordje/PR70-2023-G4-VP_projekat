using System.Runtime.Serialization;

namespace Common
{
   
    [DataContract]
    public class PvSample
    {
       
        [DataMember]
        public string SessionId { get; set; }


        [DataMember]
        public int RowIndex { get; set; }

        // ── Core channels ──────────────────────────────────────────────────

        [DataMember]
        public int Day { get; set; }

        
        [DataMember]
        public string Hour { get; set; }

        
        [DataMember]
        public double? AcPwrt { get; set; }

  
        [DataMember]
        public double? DcVolt { get; set; }

      
        [DataMember]
        public double? Temper { get; set; }

        [DataMember]
        public double? Vl1to2 { get; set; }

        [DataMember]
        public double? Vl2to3 { get; set; }

        [DataMember]
        public double? Vl3to1 { get; set; }

        [DataMember]
        public double? AcCur1 { get; set; }

 
        [DataMember]
        public double? AcVlt1 { get; set; }
    }
}
