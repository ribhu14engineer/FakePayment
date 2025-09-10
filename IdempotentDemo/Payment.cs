namespace IdempotentDemo
{
    public class Payment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid MerchantId { get; set; }
        public long AmountCents { get; set; }
        public string Currency { get; set; } = "INR";
        public string Status { get; set; } = "created";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
