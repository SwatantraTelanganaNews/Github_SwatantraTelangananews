using Microsoft.EntityFrameworkCore;

namespace SwatantraTelangana.Api;

public sealed class AppDb(DbContextOptions<AppDb> options) : DbContext(options) {
    public DbSet<AppUser> Users => Set<AppUser>(); public DbSet<District> Districts => Set<District>(); public DbSet<Category> Categories => Set<Category>(); public DbSet<NewsArticle> Articles => Set<NewsArticle>(); public DbSet<NewsSubmission> Submissions => Set<NewsSubmission>();
    protected override void OnModelCreating(ModelBuilder b) {
        b.Entity<AppUser>().HasIndex(x=>x.Email).IsUnique(); b.Entity<District>().HasIndex(x=>x.Name).IsUnique(); b.Entity<Category>().HasIndex(x=>x.Name).IsUnique(); b.Entity<NewsArticle>().HasIndex(x=>x.Slug).IsUnique();
        b.Entity<NewsArticle>().HasOne(x=>x.District).WithMany().HasForeignKey(x=>x.DistrictId).OnDelete(DeleteBehavior.Restrict); b.Entity<NewsArticle>().HasOne(x=>x.Category).WithMany().HasForeignKey(x=>x.CategoryId).OnDelete(DeleteBehavior.Restrict); b.Entity<NewsArticle>().HasOne(x=>x.Author).WithMany().HasForeignKey(x=>x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<NewsSubmission>().HasOne(x=>x.Reporter).WithMany().HasForeignKey(x=>x.ReporterId).OnDelete(DeleteBehavior.SetNull);
    }
}
public sealed class AppUser { public int Id {get;set;} public string Name {get;set;}=""; public string Email {get;set;}=""; public string PasswordHash {get;set;}=""; public string Role {get;set;}="Reporter"; public bool IsActive {get;set;}=true; public DateTime CreatedAt {get;set;} public DateTime? LastLoginAt {get;set;} }
public sealed class District { public int Id {get;set;} public string Name {get;set;}=""; public string Slug {get;set;}=""; }
public sealed class Category { public int Id {get;set;} public string Name {get;set;}=""; public string Slug {get;set;}=""; }
public sealed class NewsArticle { public int Id {get;set;} public string Title {get;set;}=""; public string Slug {get;set;}=""; public string Summary {get;set;}=""; public string Body {get;set;}=""; public string? FeaturedImage {get;set;} public int DistrictId {get;set;} public District? District {get;set;} public int CategoryId {get;set;} public Category? Category {get;set;} public int AuthorId {get;set;} public AppUser? Author {get;set;} public string Status {get;set;}="Draft"; public DateTime? PublishedAt {get;set;} public DateTime CreatedAt {get;set;}=DateTime.UtcNow; }
public sealed class NewsSubmission { public int Id {get;set;} public string Name {get;set;}=""; public string? Contact {get;set;} public string Title {get;set;}=""; public string Summary {get;set;}=""; public string? SourceNotes {get;set;} public string District {get;set;}=""; public string Category {get;set;}=""; public string Status {get;set;}="Pending"; public string SubmissionType {get;set;}="ReaderTip"; public int? ReporterId {get;set;} public AppUser? Reporter {get;set;} public DateTime SubmittedAt {get;set;} public DateTime? ReviewedAt {get;set;} public string? ReviewNotes {get;set;} }
public record LoginInput(string Email,string Password);
public record SubmissionInput(string Name,string? Contact,string District,string Category,string Title,string Summary,string? SourceNotes);
public record ReviewInput(string Status,string? Notes);
public record CreateReporterInput(string Name,string Email,string Password);
public record ArticleInput(string Title,string Summary,string Body,string District,string Category,string? FeaturedImage,string Status);
public static class Slug { public static string Make(string s) { var chars=s.ToLowerInvariant().Select(c=>char.IsLetterOrDigit(c)?c:'-').ToArray();return string.Join('-',new string(chars).Split('-',StringSplitOptions.RemoveEmptyEntries)); } }
public static class SeedData {
 public static readonly string[] Districts=["Adilabad","Bhadradri Kothagudem","Hanumakonda","Hyderabad","Jagtial","Jangaon","Jayashankar Bhupalpally","Jogulamba Gadwal","Kamareddy","Karimnagar","Khammam","Kumuram Bheem Asifabad","Mahabubabad","Mahabubnagar","Mancherial","Medak","Medchal–Malkajgiri","Mulugu","Nagarkurnool","Nalgonda","Narayanpet","Nirmal","Nizamabad","Peddapalli","Rajanna Sircilla","Rangareddy","Sangareddy","Siddipet","Suryapet","Vikarabad","Wanaparthy","Warangal","Yadadri Bhuvanagiri"];
 public static readonly string[] Categories=["Local News","Education","Politics","Business","Civic Issues","Events","Crime","Sports","Health","Entertainment"];
}
