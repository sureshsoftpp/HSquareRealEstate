using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace HSquare.Web.Models;
public class BrokerCommission : IEntity {
 public int Id {get;set;} public int LayoutId {get;set;} public int PlotSaleId {get;set;} public int PlotId {get;set;} public int CustomerId {get;set;} public int BrokerId {get;set;}
 [Required, StringLength(20)] public string CommissionType {get;set;} = "Percentage";
 [Column(TypeName="decimal(18,2)")] public decimal Rate {get;set;}
 [Column(TypeName="decimal(18,2)")] public decimal CommissionAmount {get;set;}
 [Column(TypeName="decimal(18,2)")] public decimal PaidAmount {get;set;}
 [NotMapped] public decimal PendingAmount => CommissionAmount-PaidAmount;
 [StringLength(500)] public string Remarks {get;set;}
 public PlotSale PlotSale {get;set;} public Plot Plot {get;set;} public Customer Customer {get;set;} public Broker Broker {get;set;} public ICollection<BrokerCommissionPayment> Payments {get;set;}
}
