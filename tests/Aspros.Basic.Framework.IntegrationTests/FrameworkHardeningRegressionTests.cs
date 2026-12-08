using Aspros.Base.Framework.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class FrameworkHardeningRegressionTests
{
    [Fact]
    public void XmlKey_ProducesCompatiblePrivateAndPublicKeys()
    {
        var keys = RsaHelper.XmlKey(2048);

        Assert.Equal(2, keys.Count);

        var signature = RsaHelper.RsaSign("hardening-regression", false, keys[0]);

        Assert.True(
            RsaHelper.ValidateRsaSign(
                "hardening-regression",
                false,
                keys[1],
                signature));
    }

    [Fact]
    public void RsaPublicKeyDotNet2Java_RejectsMissingRequiredXmlElement()
    {
        const string publicKey =
            "<RSAKeyValue><Exponent>AQAB</Exponent></RSAKeyValue>";

        Assert.Throws<FormatException>(
            () => RsaHelper.RsaPublicKeyDotNet2Java(publicKey));
    }

    [Fact]
    public void PrivateKeyXmlToPkcs8_RejectsMalformedBase64()
    {
        const string privateKey =
            "<RSAKeyValue>" +
            "<Modulus>not-base64!</Modulus>" +
            "<Exponent>AQAB</Exponent>" +
            "<D>AQAB</D><P>AQAB</P><Q>AQAB</Q>" +
            "<DP>AQAB</DP><DQ>AQAB</DQ><InverseQ>AQAB</InverseQ>" +
            "</RSAKeyValue>";

        Assert.Throws<FormatException>(
            () => RsaHelper.PrivateKeyXmlToPkcs8(privateKey));
    }

    [Fact]
    public async Task AddQueryFilter_PreservesNamedFiltersAndCombinesAnonymousFilters()
    {
        var options = new DbContextOptionsBuilder<QueryFilterTestContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new QueryFilterTestContext(options);
        await context.Entities.AddRangeAsync(
            new QueryFilterTestEntity { Id = 1, TenantId = 1, IsActive = false },
            new QueryFilterTestEntity { Id = 2, TenantId = 1, IsActive = true },
            new QueryFilterTestEntity { Id = 3, TenantId = 2, IsActive = false },
            new QueryFilterTestEntity { Id = 4, TenantId = 2, IsActive = true });
        await context.SaveChangesAsync();

        var filteredIds = await context.Entities
            .OrderBy(entity => entity.Id)
            .Select(entity => entity.Id)
            .ToListAsync();

        var idsWithoutTenantFilter = await context.Entities
            .IgnoreQueryFilters(["TenantFilter"])
            .OrderBy(entity => entity.Id)
            .Select(entity => entity.Id)
            .ToListAsync();

        Assert.Equal(new[] { 2 }, filteredIds);
        Assert.Equal(new[] { 2, 4 }, idsWithoutTenantFilter);
    }


    [Fact]
    public async Task AddQueryFilter_CombinesAnExistingAnonymousFilter()
    {
        var options = new DbContextOptionsBuilder<AnonymousQueryFilterTestContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new AnonymousQueryFilterTestContext(options);
        await context.Entities.AddRangeAsync(
            new QueryFilterTestEntity { Id = 1, TenantId = 1, IsActive = false },
            new QueryFilterTestEntity { Id = 2, TenantId = 1, IsActive = true },
            new QueryFilterTestEntity { Id = 3, TenantId = 2, IsActive = true });
        await context.SaveChangesAsync();

        var filteredIds = await context.Entities
            .OrderBy(entity => entity.Id)
            .Select(entity => entity.Id)
            .ToListAsync();

        Assert.Equal(new[] { 2 }, filteredIds);
    }

    private sealed class AnonymousQueryFilterTestContext(
        DbContextOptions<AnonymousQueryFilterTestContext> options) : DbContext(options)
    {
        public DbSet<QueryFilterTestEntity> Entities => Set<QueryFilterTestEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<QueryFilterTestEntity>()
                .HasQueryFilter(entity => entity.TenantId == 1);

            modelBuilder.AddQueryFilter<QueryFilterTestEntity>(
                entity => entity.IsActive);
        }
    }

    private sealed class QueryFilterTestContext(
        DbContextOptions<QueryFilterTestContext> options) : DbContext(options)
    {
        public DbSet<QueryFilterTestEntity> Entities => Set<QueryFilterTestEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<QueryFilterTestEntity>()
                .HasQueryFilter(
                    "TenantFilter",
                    entity => entity.TenantId == 1);

            modelBuilder.AddQueryFilter<QueryFilterTestEntity>(
                entity => entity.IsActive);

            modelBuilder.AddQueryFilter<QueryFilterTestEntity>(
                entity => entity.Id > 1);
        }
    }

    private sealed class QueryFilterTestEntity
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
        public bool IsActive { get; set; }
    }
}
