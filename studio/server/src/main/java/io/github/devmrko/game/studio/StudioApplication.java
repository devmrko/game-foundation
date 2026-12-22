package io.github.devmrko.game.studio;

import io.github.devmrko.foundation.jobs.jpa.JobEntity;
import io.github.devmrko.foundation.jobs.jpa.JpaJobStoreConfiguration;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.boot.persistence.autoconfigure.EntityScan;
import org.springframework.context.annotation.Import;
import org.springframework.context.annotation.Bean;
import org.springframework.web.client.RestClient;

@SpringBootApplication
@EntityScan(basePackageClasses=JobEntity.class)
@Import(JpaJobStoreConfiguration.class)
public class StudioApplication {
    public static void main(String[] args) { SpringApplication.run(StudioApplication.class, args); }
    @Bean RestClient.Builder studioRestClientBuilder(){return RestClient.builder();}
}
