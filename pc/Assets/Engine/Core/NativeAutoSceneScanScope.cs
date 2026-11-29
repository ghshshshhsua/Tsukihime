using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 public static class NativeAutoSceneScanScope
 {
  static readonly HashSet<string> supported=new HashSet<string>(StringComparer.Ordinal)
  {
   "WKST","WKAD","WKOR","IF__","IFP4","IFNX","GOTO","JUMP",
   "ZM","ZZ","ZY","MSAD","PGST","WNTY","CLO2","CLO3","CLO4","CLO5",
   "SELR","SELD","GOTS","RDST","RTST","RDAS","RDED","ATSV","END_","RTM_","RTMN","RTM2","STPV","SGMA",
   "STRC","STCH","SCH2","STCC","STCP","STCL","STZ4","STRT","STGS","FADS","FANX","STMA","SPMA","STBR","STEC","SNX2","SNX3","SNX4","STCF","STCG","SOXY","SBAS","SACL","FADE","STRA","STRR",
   "SQK2","SQS2","SHS2","SSS2","SHAF","SHOK","SHK2","SSW2",
   "VPLY","VPL2","MPLY","MFAD","MVOL","SEPL","SEFD","SEVL","VCWT","WTTM","TOMP","TOMW","WTSV"
  };
  // This is an explicit opcode scope, not a promise that arbitrary arguments
  // or an imported saved state qualify. The isolated transaction also rejects
  // diagnostics, missing resources, unknown audio provenance.
  // STRC keeps its residual across32c10; the scan never advances its clock.
  public static bool SupportsCurrentPackage(Command command)=>command!=null&&supported.Contains(command.op);
 }
}
