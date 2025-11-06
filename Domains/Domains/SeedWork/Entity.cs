namespace Domains.SeedWork
{
    public abstract class Entity : object, IEntity
    {
        public Entity() : base()
        {
            //Ordering = 10_000;

            InsertDateTime =
                GiliX.Common.Utility.Now;

            Id =
                System.Guid.NewGuid();
        }

        [System.ComponentModel.DataAnnotations.Schema.DatabaseGenerated
            (System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.None)]
        public System.Guid Id { get; protected set; }

        //[System.ComponentModel.DataAnnotations.Range
        //    (minimum: 1, maximum: 100_000, ErrorMessage = "The Ordering value must be between 1 and 100000!")]
        //public int Ordering { get; set; }

        [System.ComponentModel.DataAnnotations.Schema.DatabaseGenerated
            (System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.None)]
        public System.DateTime InsertDateTime { get; private set; }
    }
}
