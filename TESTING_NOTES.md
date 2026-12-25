
# Testing Notes

1. Total tests: 20, Passing: 20, Failing: 0.

2. Overall line coverage: 90.5%.
   Domain: 100%.
   Application: 95.8%.

3. Moq was used to mock the inventory, repository, and notification services.
   AutoFixture was used to generate valid order test data.
   Bogus was used to generate realistic customer names and emails using a fixed seed.

4. No, it is not fair. A customer paying 999.99 receives no discount, while a customer paying 1,000 receives a 100 discount and pays less overall.

5. None identified during testing.
