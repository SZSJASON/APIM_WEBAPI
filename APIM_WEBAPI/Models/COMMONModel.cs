using System.ComponentModel;
using System.Data;

namespace APIM_WEBAPI.Models
{
    public class COMMONModel : WSHELPER
    {
        #region 全域變數與建構子
        string Gv_sORG_ID;

        public COMMONModel(string ORG_ID = "1")
        {
            Gv_sORG_ID = ORG_ID;
        }
        #endregion

        #region 登入相關
        /// <summary>
        /// 【取得登入資訊】
        /// </summary>
        /// <returns></returns>
        public DataTable Pbc_GET_LOGIN_INFO(input_Param param)
        {
            //先呼叫BASE_WEBAPI驗證帳號正確性
            DataTable Lv_sRESULT = new DataTable();

            //一般登入、LOGIN頁面的登入驗證
            string Lv_sVERIFY = GetLOGIN_DATA(Gv_sORG_ID, param.EMPNO, param.PWD, param.LOGIN_FM);
            switch (Lv_sVERIFY)
            {
                case "":
                    throw new Exception("無回應資料，請重新確認！");
                case "N":
                    throw new Exception("密碼錯誤，請重新確認！");
                case "X":
                    throw new Exception("帳號不存在，請重新確認！");
                case "C":
                    throw new Exception("帳號停用，請重新確認！");
                case "O":
                    throw new Exception("其他錯誤，請重新確認！");
                case "Y":
                    Lv_sRESULT = GetData_MySQL(Pbc_GET_LOGIN_INFO_SQL(param));
                    if (Lv_sRESULT.Rows.Count == 0)
                    {
                        throw new Exception("帳號不存在或沒有權限，請重新確認！");
                    }
                    break;
            }

            return Lv_sRESULT;
        }
        public string Pbc_GET_LOGIN_INFO_SQL(input_Param param)
        {
            string Lv_sSQL = $@"SELECT A.EMPNO, A.NAME
                                  FROM CENTRAL_SJ.PS_EMPLOYEE_ALL A
                                  JOIN APIM.APIM_ADMINS B
                                    ON A.EMPNO = B.EMPNO
                                 WHERE A.ORG_ID={Gv_sORG_ID}
                                   AND A.EMPNO='{param.EMPNO}'";
            return Lv_sSQL;
        }
        #endregion

        #region 參數
        /// <summary>
        /// 【傳入的資料結構】
        /// </summary>
        public class input_Param
        {
            public string EMPNO { get; set; } = "";             //帳號 (員工工號)
            public string PWD { get; set; } = "";               //ERP密碼
            public string LOGIN_FM { get; set; } = "";          //是否為網頁登入
        }

        /// <summary>
        /// 【接收傳入的TOKEN】
        /// </summary>
        public class TokenRequest
        {
            public string Token { get; set; } = "";
        }

        //////////////////////////////////////////////////////////////////

        /// <summary>
        /// 【傳出的資料結構】
        /// </summary>
        public class output_Param
        {
            public DataTable DATA { get; set; } = new DataTable();
            public int TOTALCOUNT { get; set; } = 0;
            public string SQL { get; set; } = "";
        }
        #endregion
    }
}
