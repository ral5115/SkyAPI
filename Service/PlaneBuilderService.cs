using Newtonsoft.Json.Linq;
using SkyApi.Service.Contracts;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SkyApi.Service
{
    public class PlaneBuilderService : IPlaneBuilderService
    {
        StringBuilder _plane;

        public string BuildInitial(DataSet structure, JObject json)
        {

            try
            {
                _plane = new StringBuilder("<Linea>000000100000001");
                DataRow[] structureDetail = structure.Tables[1].Select("desc_seccion = 'Inicial'");//consulta estructura de linea inicial

                //valida su se esta enviando variable o fija la compañia
                if (structureDetail[structureDetail.Length - 1]["Fuente"].ToString() == "")
                {
                    _plane.Append(structureDetail[structureDetail.Length - 1]["ValorFijo"].ToString());
                }
                else
                {
                    _plane.Append(((string)json[structureDetail[structureDetail.Length - 1]["Fuente"].ToString()]).PadLeft(3, '0'));

                }

            }
            catch (Exception e)
            {

                throw new Exception("Hay campos de la seccion inicial que no se estan llenando", e);
            }
            _plane.Append("</Linea>");
            return _plane.ToString();
        }

        public string BuildMasters(DataSet structure, JObject json, ref int consectLine)
        {
            try
            {


                _plane = new StringBuilder();
                DataRow[] structureDetail = structure.Tables[1].Select("desc_seccion = '" + json["Conector"].ToString() + "'");//extrae estructura del encabezado o maestro
                _plane.AppendLine();
                consectLine++;
                _plane.Append("<Linea>" + (consectLine).ToString().PadLeft(7, '0'));//genera consecutivo de linea

                for (int i = 1; i < structureDetail.Length; i++)//recorre la estructura armando la linea
                {
                    //valida que sea fijo o variable
                    if (structureDetail[i]["Fuente"].ToString() == "")
                    {
                        int length = (int)(structureDetail[i]["Tamano"]);


                        //valida que sea numerico o alfanumerico
                        if (structureDetail[i]["Tipo"].ToString() == "Alfanumerico")
                        {
                            _plane.Append(structureDetail[i]["ValorFijo"].ToString().PadRight(length, ' '));
                        }
                        else
                        {
                            if (structureDetail[i]["Tipo"].ToString() == "Decimal")
                            {
                                int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                string[] decimalVal = structureDetail[i]["ValorFijo"].ToString().Split(".");
                                if (decimalVal.Count() > 1)
                                    _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                else
                                    _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");
                            }
                            else
                            {
                                _plane.Append(structureDetail[i]["ValorFijo"].ToString().PadLeft(length, '0'));
                            }

                        }

                    }
                    else
                    {
                        int length = (int)(structureDetail[i]["Tamano"]);//extrae tamaño del campo
                                                                         //valida que sea numerico o alfanumerico
                        if (structureDetail[i]["Tipo"].ToString() == "Alfanumerico")
                        {
                            var t = structureDetail[i]["Fuente"].ToString();
                            _plane.Append(((string)json[structureDetail[i]["Fuente"].ToString()]).PadRight(length, ' '));
                        }
                        else
                        {
                            if (structureDetail[i]["Tipo"].ToString() == "Decimal")
                            {
                                int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                string[] decimalVal = json[structureDetail[i]["Fuente"].ToString()].ToString().Split(".");
                                if (decimalVal.Count() > 1)
                                    _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                else
                                    _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");
                            }
                            else if (structureDetail[i]["Tipo"].ToString() == "DecimalConSigno")
                            {
                                int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                string[] decimalVal = json[structureDetail[i]["Fuente"].ToString()].ToString().Split(".");
                                if (decimalVal.Count() > 1)
                                    _plane.Append($"+{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                else
                                    _plane.Append($"+{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");
                            }
                            else
                            {
                                _plane.Append(((string)json[structureDetail[i]["Fuente"].ToString()]).PadLeft(length, '0'));
                            }
                        }

                    }
                    var a = _plane.ToString();
                }

            }
            catch (Exception e)
            {
                throw e;
            }
            _plane.Append("</Linea>");
            return _plane.ToString();
        }

        public string BuildDetails(DataSet structure, JObject json, ref int consectLine)
        {

            try
            {
                _plane = new StringBuilder();
                int sections = structure.Tables[3].Rows.Count;//extrae cantidad de secciones a recorrer de los detalles
                for (int id = 0; id < sections; id++)//recorre las secciones
                {
                    DataRow[] structureDetail = structure.Tables[2].Select("desc_seccion = '" + structure.Tables[3].Rows[id]["desc_seccion"].ToString() + "'");//extrae los detalle de la seccion en curso

                    var detailexist = json[structureDetail[0]["desc_seccion"].ToString()];//verifica que se esten enviando detalles en el json
                    if (detailexist != null)
                    {
                        int details = json[structureDetail[0]["desc_seccion"].ToString()].Count();//extrae la cantidad de detalle actual en el json

                        for (int t = 0; t < details; t++)//recorre los detalles enviados en el json
                        {
                            _plane.AppendLine();
                            consectLine++;
                            _plane.Append("<Linea>" + (consectLine).ToString().PadLeft(7, '0'));//asigna consecutivo de linea

                            for (int i = 1; i < structureDetail.Length; i++)//recorre estructura del detalle armando la linea
                            {

                                //valida que sea fijo o variable 
                                if (structureDetail[i]["Fuente"].ToString() == "")
                                {
                                    int length = (int)(structureDetail[i]["Tamano"]);
                                    //valida que sea numerico o alfanumerico
                                    if (structureDetail[i]["Tipo"].ToString() == "Alfanumerico")
                                    {
                                        _plane.Append(structureDetail[i]["ValorFijo"].ToString().PadRight(length, ' '));
                                    }
                                    else
                                    {
                                        if (structureDetail[i]["Tipo"].ToString() == "Decimal")
                                        {

                                            int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                            int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                            string[] decimalVal = structureDetail[i]["ValorFijo"].ToString().Split(".");
                                            if (decimalVal.Count() > 1)
                                                _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                            else
                                                _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");
                                        }
                                        else
                                        {
                                            _plane.Append(structureDetail[i]["ValorFijo"].ToString().PadLeft(length, '0'));
                                        }
                                    }
                                }
                                else
                                {
                                    int length = (int)(structureDetail[i]["Tamano"]);

                                    if (structureDetail[i]["Tipo"].ToString() == "Alfanumerico")
                                    {
                                        _plane.Append(((string)json[structureDetail[i]["desc_seccion"].ToString()][t][structureDetail[i]["Fuente"].ToString()]).PadRight(length, ' '));
                                    }
                                    else
                                    {
                                        //valida que sea decimal
                                        if (structureDetail[i]["Tipo"].ToString() == "Decimal")
                                        {

                                            int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                            int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                            string[] decimalVal = json[structureDetail[i]["desc_seccion"].ToString()][t][structureDetail[i]["Fuente"].ToString()].ToString().Split(".");
                                            if (decimalVal.Count() > 1)
                                                _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                            else
                                                _plane.Append($"{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");

                                        }
                                        else if (structureDetail[i]["Tipo"].ToString() == "DecimalConSigno")
                                        {
                                            int ent = int.Parse((structureDetail[i]["Enteros"]).ToString());
                                            int dec = int.Parse((structureDetail[i]["Decimales"]).ToString());
                                            string[] decimalVal = json[structureDetail[i]["desc_seccion"].ToString()][t][structureDetail[i]["Fuente"].ToString()].ToString().Split(".");
                                            if (decimalVal.Count() > 1)
                                                _plane.Append($"+{decimalVal[0].ToString().PadLeft(ent, '0')}.{decimalVal[1].ToString().PadRight(dec, '0')}");
                                            else
                                                _plane.Append($"+{decimalVal[0].ToString().PadLeft(ent, '0')}.{("0").PadRight(dec, '0')}");
                                        }
                                        else
                                        {
                                            _plane.Append(((string)json[structureDetail[i]["desc_seccion"].ToString()][t][structureDetail[i]["Fuente"].ToString()]).PadLeft(length, '0'));
                                        }
                                    }

                                }
                                var resultado = _plane.ToString();
                            }
                            _plane.Append("</Linea>");
                        }
                    }



                }
            }
            catch (Exception)
            {

                throw;
            }

            return _plane.ToString();
        }

        public string BuildFinal(DataSet structure, JObject json, ref int consectLine)
        {

            try
            {
                _plane = new StringBuilder();
                DataRow[] structureDetail = structure.Tables[1].Select("desc_seccion = 'Final'");
                _plane.AppendLine();
                consectLine++;
                _plane.Append("<Linea>" + (consectLine).ToString().PadLeft(7, '0'));

                for (int i = 0; i < structureDetail.Length; i++)
                {
                    if (structureDetail[i]["Fuente"].ToString() == "")
                    {
                        _plane.Append(structureDetail[i]["ValorFijo"].ToString());
                    }
                    else
                    {
                        _plane.Append(((string)json[structureDetail[i]["Fuente"].ToString()]).PadLeft(3, '0'));

                    }
                }
                _plane.Append("</Linea>");

            }
            catch (Exception e)
            {

                throw new Exception("Hay campos de la seccion final que no se estan llenando", e);
            }

            return _plane.ToString();
        }

        
    }
}
