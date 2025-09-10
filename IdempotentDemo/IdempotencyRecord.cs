namespace IdempotentDemo
{
    public class IdempotencyRecord
    {
        public Guid MerchantId { get; set; }
        public string IdempotencyKey { get; set; } = default!;
        public string RequestFingerprint { get; set; } = default!;
        public int Status {  get; set; }
        public int? ResponseStatus { get; set; }
        public string? ResponseBodyJson{ get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt {  get; set; } = DateTime.UtcNow;
    }
}
