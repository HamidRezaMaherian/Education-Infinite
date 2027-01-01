using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Linq.Expressions;
using System.Reflection;

namespace Edu_Infinite.Course.Infrastructure.Database
{
   internal class CourseAppDbContext(DbContextOptions<CourseAppDbContext> options) : DbContext(options)
	{
		public DbSet<CourseDefinition> Courses { get; set; }
		public DbSet<CourseCategory> Categories { get; set; }
		public DbSet<CourseContent> Contents { get; set; }
		public DbSet<CourseSection> Sections { get; set; }
		public DbSet<CourseComment> Comments { get; set; }
		public DbSet<CourseRate> Rates { get; set; }
		public DbSet<CourseQuizAttemptResult> QuizAttemptResults { get; set; }

      internal DbSet<LearnerCourseGrant> LearnerCourseGrants => Set<LearnerCourseGrant>();

      internal Task<bool> HasLearnerAccessAsync(string? learnerId, Guid courseId, CancellationToken cancellationToken = default)
      {
         if (!LearnerCourseGrant.IsValidLearnerId(learnerId) || courseId == Guid.Empty)
            return Task.FromResult(false);

         return LearnerCourseGrants.AnyAsync(g => g.LearnerId == learnerId && g.CourseId == courseId, cancellationToken);
      }

      protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<CourseVideoContent>().HasBaseType<CourseContent>();
			modelBuilder.Entity<CourseDocumentContent>().HasBaseType<CourseContent>();
			modelBuilder.Ignore<BaseDomainEvent>();
			modelBuilder.Ignore<Blob>();
			base.OnModelCreating(modelBuilder);
         var grant = modelBuilder.Entity<LearnerCourseGrant>();
         grant.ToTable("LearnerCourseGrants");
         grant.HasKey(g => new { g.CourseId, g.LearnerId }).IsClustered(false);
         var subject = grant.Property(g => g.LearnerId).HasMaxLength(LearnerCourseGrant.MaxLearnerIdLength);
         if (Database.IsSqlServer())
         {
            subject.UseCollation("Latin1_General_100_BIN2");
            // Match the database key when EF tracks two subjects that differ only by case.
            subject.Metadata.SetValueComparer(new ValueComparer<string>(
               (left, right) => string.Equals(left, right, StringComparison.Ordinal),
               value => StringComparer.Ordinal.GetHashCode(value),
               value => value));
         }
         grant.HasOne<CourseDefinition>().WithMany().HasForeignKey(g => g.CourseId);
			ApplyGlobalFilters(modelBuilder);

			modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

         var completion = modelBuilder.Entity<LearnerLessonCompletion>();
         completion.ToTable("LearnerLessonCompletions");
         completion.HasKey(i => new { i.LearnerId, i.LessonId }).IsClustered(false);
         var completionSubject = completion.Property(i => i.LearnerId).HasMaxLength(450);
         // Match the case-sensitive learner identity in EF tracking as well as in SQL.
         completionSubject.Metadata.SetValueComparer(new ValueComparer<string>(
            (left, right) => string.Equals(left, right, StringComparison.Ordinal),
            value => StringComparer.Ordinal.GetHashCode(value),
            value => value));
         if (Database.IsSqlServer())
            completionSubject.UseCollation("Latin1_General_100_BIN2");
         completion.HasOne<CourseContent>().WithMany().HasForeignKey(i => i.LessonId);
		}
		//TODO:Handle Record Deletion

		private static void ApplyGlobalFilters(ModelBuilder modelBuilder)
		{
			var entityModels = modelBuilder.Model.GetEntityTypes();

			foreach (var entityType in entityModels.Where(i => !entityModels.Any(b => b.ClrType != i.ClrType)))
			{
				var parameter = Expression.Parameter(entityType.ClrType, "e");
				var body = Expression.Equal(
					 Expression.Call(typeof(EF), nameof(EF.Property), new[] { typeof(bool) }, parameter, Expression.Constant("IsDelete")),
					 Expression.Constant(false));

				modelBuilder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
			}

		}
	}
}
