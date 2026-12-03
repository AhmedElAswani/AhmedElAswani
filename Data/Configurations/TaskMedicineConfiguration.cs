using MediTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Data.Configurations;

public sealed class TaskMedicineConfiguration : IEntityTypeConfiguration<TaskMedicine>
{
    public void Configure(EntityTypeBuilder<TaskMedicine> taskMedicine)
    {
        taskMedicine.ToTable("TaskMedicines");
        taskMedicine.HasKey(entity => new { entity.TaskId, entity.MedicineId });
        taskMedicine.Property(entity => entity.CompanyId).IsRequired();
        taskMedicine.Property(entity => entity.TaskId).IsRequired();
        taskMedicine.Property(entity => entity.MedicineId).IsRequired();

        taskMedicine.HasOne<TaskEntity>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.TaskId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        taskMedicine.HasOne<Medicine>()
            .WithMany()
            .HasForeignKey(entity => new { entity.CompanyId, entity.MedicineId })
            .HasPrincipalKey(entity => new { entity.CompanyId, entity.Id })
            .OnDelete(DeleteBehavior.NoAction);

        taskMedicine.HasIndex(entity => new
        {
            entity.CompanyId,
            entity.MedicineId
        });
    }
}
