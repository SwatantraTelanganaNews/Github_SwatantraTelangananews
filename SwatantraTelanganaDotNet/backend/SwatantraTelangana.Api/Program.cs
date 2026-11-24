using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SwatantraTelangana.Api;

var builder = WebApplication.CreateBuilder(args);
var dbProvider = builder.Configuration["Database:Provider"] ?? "MySql";
var mysqlConnection = builder.Configuration.GetConnectionString("MySql");
var sqlServerConnection = builder.Configuration.GetConnectionString("SqlServer");
builder.Services.AddDbContext<AppDb>(options =>
{
    if (dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrWhiteSpace(sqlServerConnection)) throw new InvalidOperationException("ConnectionStrings:SqlServer is required when Database:Provider=SqlServer.");
        options.UseSqlServer(sqlServerConnection);
    }
    else
    {
        if (string.IsNullOrWhiteSpace(mysqlConnection)) throw new InvalidOperationException("ConnectionStrings:MySql is required when Database:Provider=MySql.");
        options.UseMySql(mysqlConnection, ServerVersion.AutoDetect(mysqlConnection));
    }
});
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddCors(o => o.AddPolicy("site", p => p.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5500", "http://localhost:5000", "https://localhost:5001"]).AllowAnyHeader().AllowAnyMethod()));
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Set Jwt__Key to a unique secret of at least 32 characters.");
if (jwtKey.Length < 32) throw new InvalidOperationException("Jwt__Key must contain at least 32 characters.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => {
    o.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true, ValidIssuer = builder.Configuration["Jwt:Issuer"], ValidAudience = builder.Configuration["Jwt:Audience"], IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)), ClockSkew = TimeSpan.FromSeconds(30) };
});
builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
var app = builder.Build();
app.UseExceptionHandler(); if (!app.Environment.IsDevelopment()) app.UseHsts(); if (!string.IsNullOrEmpty(builder.Configuration["ASPNETCORE_HTTPS_PORT"])) app.UseHttpsRedirection(); app.UseCors("site"); app.UseDefaultFiles(); app.UseStaticFiles(); app.UseAuthentication(); app.UseAuthorization();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

// Initial schema and first administrator. Change the configured password immediately after first login.
using (var scope = app.Services.CreateScope()) {
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    await db.Database.EnsureCreatedAsync();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
    var adminEmail = app.Configuration["Admin:Email"];
    var adminPassword = app.Configuration["Admin:Password"];
    if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword) || adminPassword.Length < 12)
        throw new InvalidOperationException("Configure Admin__Email and Admin__Password (minimum 12 characters) before starting the application.");
    var email = adminEmail.Trim().ToLowerInvariant();
    if (!await db.Users.AnyAsync(x => x.Email == email))
    {
        var admin = new AppUser { Name = app.Configuration["Admin:Name"] ?? "Super Admin", Email = email, Role = "Admin", IsActive = true, CreatedAt = DateTime.UtcNow };
        admin.PasswordHash = hasher.HashPassword(admin, adminPassword); db.Users.Add(admin);
    }
    if (!await db.Districts.AnyAsync()) db.Districts.AddRange(SeedData.Districts.Select(n => new District { Name=n, Slug=Slug.Make(n) }));
    if (!await db.Categories.AnyAsync()) db.Categories.AddRange(SeedData.Categories.Select(n => new Category { Name=n, Slug=Slug.Make(n) }));
    await db.SaveChangesAsync();
}

app.MapGet("/api/health", () => Results.Ok(new { status="ok", service="Swatantra Telangana API" }));
app.MapGet("/api/districts", async (AppDb db) => Results.Ok(await db.Districts.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new {x.Id,x.Name,x.Slug}).ToListAsync()));
app.MapGet("/api/categories", async (AppDb db) => Results.Ok(await db.Categories.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new {x.Id,x.Name,x.Slug}).ToListAsync()));
app.MapGet("/api/news", async (AppDb db, string? q, string? district, string? category, int page=1, int pageSize=12) => {
    page=Math.Max(1,page); pageSize=Math.Clamp(pageSize,1,50);
    var query=db.Articles.AsNoTracking().Include(x=>x.District).Include(x=>x.Category).Include(x=>x.Author).Where(x=>x.Status=="Published");
    if(!string.IsNullOrWhiteSpace(q)) query=query.Where(x=>x.Title.Contains(q)||x.Summary.Contains(q)||x.Body.Contains(q));
    if(!string.IsNullOrWhiteSpace(district)) query=query.Where(x=>x.District!.Name==district);
    if(!string.IsNullOrWhiteSpace(category)) query=query.Where(x=>x.Category!.Name==category);
    var total=await query.CountAsync(); var rows=await query.OrderByDescending(x=>x.PublishedAt).Skip((page-1)*pageSize).Take(pageSize).Select(x=>new {x.Id,x.Title,x.Slug,x.Summary,x.FeaturedImage,x.PublishedAt,District=x.District!.Name,Category=x.Category!.Name,By=x.Author!.Name}).ToListAsync();
    return Results.Ok(new {page,pageSize,total,items=rows});
});
app.MapGet("/api/news/{slug}", async (string slug, AppDb db) => { var x=await db.Articles.AsNoTracking().Include(a=>a.District).Include(a=>a.Category).Include(a=>a.Author).FirstOrDefaultAsync(a=>a.Slug==slug&&a.Status=="Published"); return x is null?Results.NotFound():Results.Ok(new {x.Id,x.Title,x.Slug,x.Summary,x.Body,x.FeaturedImage,x.PublishedAt,District=x.District!.Name,Category=x.Category!.Name,By=x.Author!.Name}); });
app.MapPost("/api/tips", async (SubmissionInput input, AppDb db) => {
    var err=ValidateSubmission(input); if(err is not null) return Results.BadRequest(new {message=err});
    var sub=new NewsSubmission { Name=input.Name.Trim(),Contact=input.Contact?.Trim(),Title=input.Title.Trim(),Summary=input.Summary.Trim(),SourceNotes=input.SourceNotes?.Trim(),District=input.District.Trim(),Category=input.Category.Trim(),Status="Pending",SubmittedAt=DateTime.UtcNow,SubmissionType="ReaderTip"};
    db.Submissions.Add(sub); await db.SaveChangesAsync(); return Results.Created($"/api/submissions/{sub.Id}",new {sub.Id,message="Thank you. Your news tip has been sent to the newsroom for review."});
});
app.MapPost("/api/auth/login", async (LoginInput input, AppDb db, IPasswordHasher<AppUser> hasher, IConfiguration cfg) => {
    var user=await db.Users.FirstOrDefaultAsync(x=>x.Email==input.Email.ToLower());
    if(user is null||!user.IsActive||hasher.VerifyHashedPassword(user,user.PasswordHash,input.Password)==PasswordVerificationResult.Failed) return Results.Unauthorized();
    var claims=new[]{new Claim(ClaimTypes.NameIdentifier,user.Id.ToString()),new Claim(ClaimTypes.Name,user.Name),new Claim(ClaimTypes.Email,user.Email),new Claim(ClaimTypes.Role,user.Role)};
    var key=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!)); var token=new JwtSecurityToken(cfg["Jwt:Issuer"],cfg["Jwt:Audience"],claims,expires:DateTime.UtcNow.AddHours(8),signingCredentials:new SigningCredentials(key,SecurityAlgorithms.HmacSha256));
    user.LastLoginAt=DateTime.UtcNow; await db.SaveChangesAsync(); return Results.Ok(new {token=new JwtSecurityTokenHandler().WriteToken(token),expiresAt=token.ValidTo,user=new {user.Id,user.Name,user.Email,user.Role}});
});
app.MapPost("/api/reporter/submissions", async (SubmissionInput input, ClaimsPrincipal principal, AppDb db) => {
    var err=ValidateSubmission(input); if(err is not null) return Results.BadRequest(new {message=err});
    var id=int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var sub=new NewsSubmission {Name=principal.Identity!.Name??input.Name,Contact=input.Contact,Title=input.Title.Trim(),Summary=input.Summary.Trim(),SourceNotes=input.SourceNotes,District=input.District.Trim(),Category=input.Category.Trim(),Status="Pending",SubmittedAt=DateTime.UtcNow,SubmissionType="ReporterStory",ReporterId=id};
    db.Submissions.Add(sub); await db.SaveChangesAsync(); return Results.Created($"/api/submissions/{sub.Id}",new {sub.Id,message="Story submitted for editorial review."});
}).RequireAuthorization(p=>p.RequireRole("Reporter","Editor","Admin"));
app.MapGet("/api/reporter/submissions", async (ClaimsPrincipal p, AppDb db) => { var id=int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!); return Results.Ok(await db.Submissions.AsNoTracking().Where(x=>x.ReporterId==id).OrderByDescending(x=>x.SubmittedAt).Select(x=>new{x.Id,x.Title,x.Status,x.SubmittedAt,x.District,x.Category}).ToListAsync()); }).RequireAuthorization(p=>p.RequireRole("Reporter","Editor","Admin"));
app.MapGet("/api/admin/submissions", async (string? status, AppDb db) => { var q=db.Submissions.AsNoTracking(); if(!string.IsNullOrWhiteSpace(status)) q=q.Where(x=>x.Status==status); return Results.Ok(await q.OrderByDescending(x=>x.SubmittedAt).Select(x=>new{x.Id,x.Name,x.Contact,x.Title,x.Summary,x.SourceNotes,x.District,x.Category,x.Status,x.SubmittedAt,x.SubmissionType}).ToListAsync()); }).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.MapPut("/api/admin/submissions/{id:int}/review", async (int id, ReviewInput input, AppDb db) => {
    if(input.Status is not ("Approved" or "Rejected")) return Results.BadRequest(new{message="Status must be Approved or Rejected."});
    var s=await db.Submissions.FirstOrDefaultAsync(x=>x.Id==id); if(s is null)return Results.NotFound(); s.Status=input.Status; s.ReviewedAt=DateTime.UtcNow; s.ReviewNotes=input.Notes;
    if(input.Status=="Approved") { var district=await db.Districts.FirstOrDefaultAsync(x=>x.Name==s.District); var category=await db.Categories.FirstOrDefaultAsync(x=>x.Name==s.Category); if(district is null||category is null)return Results.BadRequest(new{message="Unknown district or category."}); var slug=Slug.Make(s.Title)+"-"+Guid.NewGuid().ToString("N")[..6]; db.Articles.Add(new NewsArticle{Title=s.Title,Slug=slug,Summary=s.Summary,Body=s.Summary,DistrictId=district.Id,CategoryId=category.Id,AuthorId=s.ReporterId??1,Status="Published",PublishedAt=DateTime.UtcNow}); }
    await db.SaveChangesAsync(); return Results.Ok(new{message=input.Status=="Approved"?"Approved and published.":"Submission rejected."});
}).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.MapDelete("/api/admin/submissions/{id:int}", async (int id, AppDb db)=>{var s=await db.Submissions.FindAsync(id);if(s is null)return Results.NotFound();db.Submissions.Remove(s);await db.SaveChangesAsync();return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Admin"));
app.MapGet("/api/admin/news", async (AppDb db) => Results.Ok(await db.Articles.AsNoTracking().Include(x=>x.District).Include(x=>x.Category).OrderByDescending(x=>x.CreatedAt).Select(x=>new{x.Id,x.Title,x.Slug,x.Summary,x.Status,x.PublishedAt,District=x.District!.Name,Category=x.Category!.Name}).ToListAsync())).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.MapPost("/api/admin/news", async (ArticleInput input, AppDb db, ClaimsPrincipal p) => {
    if(string.IsNullOrWhiteSpace(input.Title)||string.IsNullOrWhiteSpace(input.Summary)||string.IsNullOrWhiteSpace(input.Body))return Results.BadRequest(new{message="Title, summary and body are required."});
    var district=await db.Districts.FirstOrDefaultAsync(x=>x.Name==input.District);var category=await db.Categories.FirstOrDefaultAsync(x=>x.Name==input.Category);if(district is null||category is null)return Results.BadRequest(new{message="Select a valid district and category."});
    var author=int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);var slug=Slug.Make(input.Title)+"-"+Guid.NewGuid().ToString("N")[..6];var a=new NewsArticle{Title=input.Title.Trim(),Slug=slug,Summary=input.Summary.Trim(),Body=input.Body,DistrictId=district.Id,CategoryId=category.Id,AuthorId=author,FeaturedImage=input.FeaturedImage,Status=input.Status=="Published"?"Published":"Draft",PublishedAt=input.Status=="Published"?DateTime.UtcNow:null};db.Articles.Add(a);await db.SaveChangesAsync();return Results.Created($"/api/news/{a.Slug}",new{a.Id,a.Slug});
}).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.MapPut("/api/admin/news/{id:int}", async (int id, ArticleInput input, AppDb db) => {var a=await db.Articles.FindAsync(id);if(a is null)return Results.NotFound();var district=await db.Districts.FirstOrDefaultAsync(x=>x.Name==input.District);var category=await db.Categories.FirstOrDefaultAsync(x=>x.Name==input.Category);if(district is null||category is null)return Results.BadRequest(new{message="Select a valid district and category."});a.Title=input.Title.Trim();a.Summary=input.Summary.Trim();a.Body=input.Body;a.FeaturedImage=input.FeaturedImage;a.DistrictId=district.Id;a.CategoryId=category.Id;a.Status=input.Status=="Published"?"Published":"Draft";a.PublishedAt=a.Status=="Published"?(a.PublishedAt??DateTime.UtcNow):null;await db.SaveChangesAsync();return Results.Ok(new{message="Article updated."});}).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.MapDelete("/api/admin/news/{id:int}", async (int id, AppDb db)=>{var a=await db.Articles.FindAsync(id);if(a is null)return Results.NotFound();db.Articles.Remove(a);await db.SaveChangesAsync();return Results.NoContent();}).RequireAuthorization(p=>p.RequireRole("Admin"));
app.MapPost("/api/admin/reporters", async (CreateReporterInput input, AppDb db, IPasswordHasher<AppUser> hasher) => { if(string.IsNullOrWhiteSpace(input.Email)||input.Password.Length<12)return Results.BadRequest(new{message="Email is required and password must be at least 12 characters."}); var email=input.Email.Trim().ToLower();if(await db.Users.AnyAsync(x=>x.Email==email))return Results.Conflict(new{message="Email already exists."});var u=new AppUser{Name=input.Name.Trim(),Email=email,Role="Reporter",IsActive=true,CreatedAt=DateTime.UtcNow};u.PasswordHash=hasher.HashPassword(u,input.Password);db.Users.Add(u);await db.SaveChangesAsync();return Results.Created($"/api/admin/reporters/{u.Id}",new{u.Id,u.Name,u.Email,u.Role});}).RequireAuthorization(p=>p.RequireRole("Admin"));
app.MapPost("/api/admin/upload", async (HttpRequest req, IWebHostEnvironment env) => { if(!req.HasFormContentType)return Results.BadRequest();var form=await req.ReadFormAsync();var file=form.Files.GetFile("file");if(file is null||file.Length==0)return Results.BadRequest(new{message="Select an image."});var ext=Path.GetExtension(file.FileName).ToLowerInvariant();if(!new[]{".jpg",".jpeg",".png",".webp"}.Contains(ext)||file.Length>5*1024*1024)return Results.BadRequest(new{message="Only JPG, PNG or WebP images up to 5 MB are allowed."});var dir=Path.Combine(env.WebRootPath??"wwwroot","uploads");Directory.CreateDirectory(dir);var name=$"{Guid.NewGuid():N}{ext}";await using var stream=File.Create(Path.Combine(dir,name));await file.CopyToAsync(stream);return Results.Ok(new{url=$"/uploads/{name}"});}).RequireAuthorization(p=>p.RequireRole("Admin","Editor"));
app.Run();

static string? ValidateSubmission(SubmissionInput x) { if(string.IsNullOrWhiteSpace(x.Name)||string.IsNullOrWhiteSpace(x.Title)||string.IsNullOrWhiteSpace(x.Summary)||string.IsNullOrWhiteSpace(x.District)||string.IsNullOrWhiteSpace(x.Category))return "Name, headline, story, district and category are required."; if(x.Title.Length>180||x.Summary.Length>10000)return "Headline or story is too long.";return null; }
