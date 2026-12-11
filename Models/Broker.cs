using System.ComponentModel.DataAnnotations;
namespace HSquare.Web.Models;
public class Broker : IEntity {
 public int Id {get;set;}
 public int LayoutId {get;set;}
 [Required, StringLength(150)] public string Name {get;set;}
 [StringLength(100)] public string Mobile {get;set;}
 [StringLength(150)] public string Email {get;set;}
 [StringLength(500)] public string Address {get;set;}
 public int? AppUserId {get;set;}
 public bool IsActive {get;set;}=true;
 public PropertyLayout Layout {get;set;}
 public AppUser AppUser {get;set;}
}
