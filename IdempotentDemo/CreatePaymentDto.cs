namespace IdempotentDemo
{
    public class CreatePaymentDto
    {
        public long AmountCents { get; set; }
        public string? Currency {  get; set; }
    }
}
