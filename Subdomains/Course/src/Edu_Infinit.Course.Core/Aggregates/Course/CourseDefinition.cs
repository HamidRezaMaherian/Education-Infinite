using Edu_Infinite.Course.Core.Aggregates.Course.Validators;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.Interfaces;
using Edu_Infinite.SharedKernel.ValueObjects;
using FluentValidation;
using Edu_Infinite.Course.Core.Aggregates.Course.Events;
using Edu_Infinit.Course.Core.Aggregates.Category;

namespace Edu_Infinite.Course.Core.Aggregates.Course
{
	public class CourseDefinition : BaseEntity<Guid>, IAggregateRoot
	{
		private static CourseDefinitionValidator _valiator = new();
		public CourseDefinition(Guid id, string name, string shortDescription, string description, decimal fullPrice, Blob mainImage, Blob introVideo, Guid categoryId, string instructorUserName, SkillLevel level)
		{
			Id = id;
			Name = name;
			ShortDescription = shortDescription;
			Description = description;
			FullPrice = fullPrice;
			MainImage = mainImage;
			IntroVideo = introVideo;
			Level = level;
			CategoryId = categoryId;
			InstructorUserName = instructorUserName;
			_valiator.ValidateAndThrow(this);
		}
		public CourseDefinition(string name, string shortDescription, string instructorId, string description, decimal fullPrice, Blob mainImage, Blob introVideo, Guid categoryId, SkillLevel level) : this(new Guid(), name, shortDescription, description, fullPrice, mainImage, introVideo, categoryId, instructorId, level)
		{

		}

		public bool IsDraft { get; private set; }
		public string Name { get; private set; }
		public string ShortDescription { get; private set; }
		public string Description { get; private set; }
		public decimal FullPrice { get; private set; }

		public Blob MainImage { get; private set; }

		public Blob IntroVideo { get; private set; }

		public SkillLevel Level { get; private set; }
		public Guid CategoryId { get; private set; }
		public string InstructorUserName { get; init; }
		public CourseCategory Category { get; }

      private readonly List<CourseSection> _sections = new();
      public ICollection<CourseSection> Sections => _sections
         .OrderBy(section => section.Id == 0)
         .ThenBy(section => section.Id)
         .ToList()
         .AsReadOnly();

      private IList<CourseComment> _comments;
      public ICollection<CourseComment> Comments => _comments.AsReadOnly();

      private IList<CourseRate> _rates;
      public ICollection<CourseRate> Rates => _rates.AsReadOnly();

      public CourseDefinition AddComment(CourseComment comment)
      {
         //_valiator.ValidateNewSection(this, section);
         _comments.Add(comment);
         _events.Add(new NewCourseCommentAddedEvent(comment, Id));
         return this;
      }
      public CourseDefinition AddRate(CourseRate rate)
      {
         //_valiator.ValidateNewSection(this, section);
         _rates.Add(rate);
         _events.Add(new NewCourseRateAddedEvent(rate, Id));
         return this;
      }
      public CourseDefinition AddSection(CourseSection section)
		{
			_valiator.ValidateNewSection(this, section);
			section.DefinitionId = Id;
			_sections.Add(section);
			_events.Add(new NewCourseSectionAddedEvent(section, Id));
			return this;
		}
		public static CourseDefinition CreateDraft(CourseDraftDetails details, string instructorUserName)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(instructorUserName);
			return new CourseDefinition(Guid.NewGuid(), details.Name, details.ShortDescription, details.Description,
				details.FullPrice, details.MainImage, details.IntroVideo, details.CategoryId, instructorUserName, details.Level)
			{
				IsDraft = true
			};
		}

		public void Publish()
		{
			if (!IsDraft)
				throw new InvalidOperationException("Only drafts can be published.");

			_valiator.ValidateForPublication(this);
			IsDraft = false;
		}

		public void EditDraft(CourseDraftDetails? details, CourseDraftSectionEdit? sectionEdit)
		{
			if (!IsDraft)
				throw new InvalidOperationException("Only drafts can be edited through this operation.");

			var updated = details is null ? null : new CourseDefinition(Id, details.Name, details.ShortDescription,
				details.Description, details.FullPrice, details.MainImage, details.IntroVideo, details.CategoryId,
				InstructorUserName, details.Level);

			if (sectionEdit is not null)
				EditDraftSection(sectionEdit);

			if (updated is not null)
			{
				Name = updated.Name;
				ShortDescription = updated.ShortDescription;
				Description = updated.Description;
				FullPrice = updated.FullPrice;
				MainImage = updated.MainImage;
				IntroVideo = updated.IntroVideo;
				CategoryId = updated.CategoryId;
				Level = updated.Level;
			}
		}

		private void EditDraftSection(CourseDraftSectionEdit edit)
		{
			var section = edit.SectionId is int id
				? _sections.SingleOrDefault(i => i.Id == id)
					?? throw new ArgumentException("The section does not belong to this draft.", nameof(edit))
				: new CourseSection(edit.Name);

			_valiator.ValidateSectionName(this, edit.Name, edit.SectionId is null ? null : section);
			section.ApplyDraftEdit(edit);

			if (edit.SectionId is null)
				AddSection(section);
		}

		public CourseDefinition SetLevel(SkillLevel level)
		{
			Level = level;
			return this;
		}
		public CourseDefinition SetMainImage(Blob image)
		{
			MainImage = image;
			return this;
		}
		public CourseDefinition SetVideo(Blob introVideo)
		{
			IntroVideo = introVideo;
			return this;
		}
		public CourseDefinition SetShortDescription(string shortDesc)
		{
			ShortDescription = shortDesc;
			return this;
		}
		public CourseDefinition SetDescription(string description)
		{
			Description = description;
			return this;
		}
		public CourseDefinition SetPrice(decimal price)
		{
			FullPrice = price;
			return this;
		}
		public void SaveCourse()
		{
			_valiator.Validate(this);
			_events.Add(new EntitySavedEvent<CourseDefinition>(this));
		}
	}
}
