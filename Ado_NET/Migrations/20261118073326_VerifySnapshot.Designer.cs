using Kpz.Lab2.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Kpz.Lab2.Migrations;

[DbContext(typeof(KpzDbContext))]
[Migration("20261118073326_VerifySnapshot")]
partial class VerifySnapshot
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        AddTripComments.BuildHistoricalModel(modelBuilder);
}
