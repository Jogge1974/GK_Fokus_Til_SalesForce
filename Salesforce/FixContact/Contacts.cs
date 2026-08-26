using System.Collections.Generic;

namespace MigrateFokusToSF
{
    public class SfContactFull
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }

        public List<SfAccountContactRelation> AccountRelations { get; set; }
        public List<SfContactLocation> Locations { get; set; }
    }

    public class SfAccountContactRelation
    {
        public string Id { get; set; }
        public string AccountId { get; set; }
        public string Role { get; set; }
    }

    public class SfContactLocation
    {
        public string Id { get; set; }
        public string LocationId { get; set; }
        public string Role { get; set; }
    }
}