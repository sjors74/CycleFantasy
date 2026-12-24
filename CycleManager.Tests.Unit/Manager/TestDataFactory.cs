using CycleManager.Domain.Dto;
using CycleManager.Domain.Models;
using Domain.Dto;
using Domain.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using WebCycleManager.Models;
using WebCycleManager.Models.ViewModel;

namespace CycleManager.Tests.Unit.Manager
{
    public static class TestDataFactory
    {
        public static List<Team> FakeTeams() => new()
        {
            new Team { TeamId = 1, CurrentTeamName = "Team A", Country = new Country { CountryNameShort = "NL", CountryNameLong = "Nederland" } },
            new Team { TeamId = 2, CurrentTeamName = "Team B", Country = new Country { CountryNameShort = "BE", CountryNameLong = "België" } }
        };

        public static Team FakeTeamWithCompetitors(int year) => new()
        {
            TeamId = 1,
            CurrentTeamName = "TestTeam",
            Country = new Country { CountryNameShort = "NL" },
            TeamYears = new List<TeamYear>
            {
                new()
                {
                    TeamYearId = 1,
                    SeasonYearId = 1,
                    Year = year,
                    SeasonYear = new SeasonYear { SeasonYearId = 1, Year = year },
                    Name = "TestTeam"
                }
            }
        };

        public static Team FakeTeamWithYears() => new()
        {
            TeamId = 1,
            CurrentTeamName = "Team Edit",
            CountryId = 2,
            Country = new Country { CountryId = 2, CountryNameLong = "België" },
            TeamYears = new List<TeamYear>
            {
                new() {
                    TeamYearId = 1,
                    SeasonYearId = 1, 
                    SeasonYear = new SeasonYear
                    {
                        SeasonYearId = 1, Year = 2024, Active = true
                    },
                    Name = "EditTeam2025" 
                }
            }
        };

        public static List<Country> FakeCountries() => new()
        {
            new Country { CountryId = 1, CountryNameLong = "Nederland", CountryNameShort = "NL" },
            new Country { CountryId = 2, CountryNameLong = "België", CountryNameShort = "BE" },
            new Country { CountryId = 3, CountryNameLong = "Duitsland", CountryNameShort = "DE" }
        };

        public static List<Event> CreateEvents(int count = 1)
        {
            return [.. Enumerable.Range(1, count)
                .Select(i => new Event
                {
                    EventId = i,
                    EventName = $"Event {i}",
                    EventYear = 2020 + i,
                    StartDate = DateTime.Now.AddDays(-10),
                    EndDate = DateTime.Now.AddDays(10)
                })];
        }

        public static Stage CreateStage(int id = 1)
        {
            return new Stage
            {
                Id = id,
                StageName = $"Stage {id}",
                StageOrder = id,
                StageDate = DateTime.Now,
                StartLocation = "Start City",
                FinishLocation = "Finish City",
                EventId = 1,
                Event = new Event
                {
                    EventId = 1,
                    EventName = "Tour de Test",
                    StartDate = DateTime.Today.AddDays(-1),
                    EndDate = DateTime.Today.AddDays(3),
                    EventYear = DateTime.Today.Year
                }
            };
        }

        public static StageCreateViewModel CreateStageCreateViewModel(int eventId = 1)
        {
            return new StageCreateViewModel
            {
                EventId = eventId,
                StageName = "Test Stage",
                StageDate = DateTime.Now,
                StageOrder = 1,
                StartLocation = "Start City",
                FinishLocation = "Finish City",
                Events = CreateEvents(2)
                    .Select(e => new SelectListItem { Value = e.EventId.ToString(), Text = e.EventName })
            };
        }

        public static StageViewModel CreateStageViewModel(Stage stage)
        {
            return new StageViewModel
            {
                StageId = stage.Id,
                EventId = stage.EventId,
                StageName = stage.StageName,
                StageOrder = stage.StageOrder,
                StageDate = DateOnly.FromDateTime(stage.StageDate),
                StartLocation = stage.StartLocation,
                FinishLocation = stage.FinishLocation,
                NoScore = stage.NoScore,
                NoScoreDescription = stage.NoScoreDescription
            };
        }

        public static List<CompetitorDto> CreateCompetitorDtos(int count)
        {
            return [.. Enumerable.Range(1, count)
                .Select(i => new CompetitorDto
                {
                    CompetitorId = i,
                    FirstName = $"Rider{i}",
                    LastName = $"Lastname{i}",
                    PcsName = $"PCS{i}", 
                    CountryShort = $"Country{i}", 
                    CurrentTeamName = $"Team{i}"
                })];
        }

        public static Competitor CreateCompetitor()
        {
            return new Competitor
            {
                CompetitorId = 1,
                FirstName = "Remco",
                LastName = "Evenepoel",
                CountryId = 1,
                PcsName = "EvenepoelR",
                Country = new Country
                {
                    CountryId = 1,
                    CountryNameLong = "Belgium"
                },
                CompetitorInTeams = new List<CompetitorInTeam>()
            };
        }

        public static List<Competitor> CreateCompetitors(int count)
        {
            return [.. Enumerable.Range(1, count)
                .Select(i => new Competitor
                {
                    CompetitorId = i,
                    FirstName = $"First{i}",
                    LastName = $"Last{i}",
                    CountryId = i,
                    Country = new Country
                    {
                        CountryId = i,
                        CountryNameLong = $"Country{i}"
                    }
                })];
        }

        public static Competitor CreateCompetitorWithTeam()
        {
            var team = new Team
            {
                TeamId = 1,
                CurrentTeamName = "Soudal Quick-Step"
            };

            var teamYear = new TeamYear
            {
                TeamYearId = 1,
                Name = "Soudal Quick-Step 2024",
                TeamId = 1,
                SeasonYearId = 2024,
            };

            var competitor = new Competitor
            {
                CompetitorId = 1,
                FirstName = "Remco",
                LastName = "Evenepoel",
                Country = new Country
                {
                    CountryId = 1,
                    CountryNameLong = "Belgium"
                },
                PcsName = "EvenepoelR",
                CompetitorInTeams = new List<CompetitorInTeam>
                {
                    new() {
                        Id = 1,
                        CompetitorId = 1,
                        TeamYearId = 1,
                        TeamYear = teamYear,
                        IsNationalChampion = true
                    }
                }
            };

            return competitor;
        }

        public static CreateCompetitorViewModel CreateValidCreateCompetitorViewModel()
        {
            return new CreateCompetitorViewModel
            {
                CompetitorId = 0,
                FirstName = "Wout",
                LastName = "Van Aert",
                PcsName = "VanAertW",
                CountryId = 1,
                TeamYearId = 1,
                IsNationalChampion = false
            };
        }

        public static CompetitorEditDto CreateCompetitorEditDto()
        {
            return new CompetitorEditDto
            {
                CompetitorId = 1,
                FirstName = "Tadej",
                LastName = "Pogacar",
                PcsName = "PogacarT",
                PcsScraperName = "TadejP",
                CountryId = 1,

                SelectedSeasonYearId = 2024,
                SelectedTeamYearId = 1,

                Countries = new List<CountryDto>
                {
                    new() {
                        Id = 1,
                        CountryNameLong = "Slovenia"
                    },
                    new() {
                        Id = 2,
                        CountryNameLong = "Belgium"
                    }
                },

                Teams = new List<TeamYearDto>
                {
                    new() {
                        TeamYearId = 1,
                        Name = "UAE Team Emirates"
                    },
                    new() {
                        TeamYearId = 2,
                        Name = "Jumbo-Visma",
                    }
                },

                AvailableYears = new List<SeasonYearDto>
                {
                    new() {
                        SeasonYearId = 2023,
                        Year = 2023
                    },
                    new() {
                        SeasonYearId = 2024,
                        Year = 2024
                    },
                    new() {
                        SeasonYearId = 2025,
                        Year = 2025
                    }
                },

                CompetitorInTeams = new List<CompetitorInTeamDto>
                {
                    new() {
                        CompetitorInTeamId = 1,
                        TeamYearId = 1,
                        SeasonYearId = 2024,
                        Year = 2024,
                        TeamName = "UAE Team Emirates",
                        IsNationalChampion = false
                    }
                }
            };
        }

        public static CompetitorEditInputModel CreateCompetitorEditInputModel()
        {
            return new CompetitorEditInputModel
            {
                CompetitorId = 1,
                FirstName = "Jan",
                LastName = "Jansen",
                CountryId = 1,
                CompetitorInTeams = new List<CompetitorInTeamInputModel>(),
            };
        }

        public static Event CreateEvent(
            int id = 1,
            string name = "Race1",
            int teamCount = 0,
            int stageCount = 0)
        {
            var e = new Event
            {
                EventId = id,
                EventName = name,
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(1),
                EventTeams = new List<EventTeam>(),
                Stages = new List<Stage>()
            };

            for (int i = 1; i <= teamCount; i++)
            {
                e.EventTeams.Add(new EventTeam
                {
                    EventId = id,
                    TeamId = i
                });
            }

            for (int i = 1; i <= stageCount; i++)
            {
                e.Stages.Add(new Stage
                {
                    Id = i,
                    EventId = id,
                    StageName = $"Stage {i}"
                });
            }

            return e;
        }

        public static EventItemViewModel CreateEventViewModel(
            int id = 1,
            string name = "Race1",
            int selectedTeams = 0,
            int stages = 0)
        {
            return new EventItemViewModel
            {
                Id = id,
                Name = name,
                SelectedTeamsCount = selectedTeams,
                StagesInEvent = stages
            };
        }

        public static List<Team> CreateTeams(int count = 3)
        {
            var list = new List<Team>();
            for (int i = 1; i <= count; i++)
            {
                list.Add(new Team
                {
                    TeamId = i,
                    CurrentTeamName = $"Team {i}"
                });
            }
            return list;
        }

        public static List<Stage> CreateStages(int count = 3, int eventId = 1)
        {
            var list = new List<Stage>();
            for (int i = 1; i <= count; i++)
            {
                list.Add(new Stage
                {
                    Id = i,
                    EventId = eventId,
                    StageName = $"Stage {i}"
                });
            }
            return list;
        }

        //public static List<Event> CreateEvents(int count = 3)
        //{
        //    var list = new List<Event>();
        //    for (int i = 1; i <= count; i++)
        //    {
        //        list.Add(CreateEvent(id: i, name: $"Event {i}"));
        //    }
        //    return list;
        //}
    }
}